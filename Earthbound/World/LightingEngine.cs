using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    internal class LightingEngine
    {
        private WorldClass world;
        private Queue<Vector3i> lightQueue = new Queue<Vector3i>();
        private Queue<Vector3i> removalQueue = new Queue<Vector3i>();

        public LightingEngine(WorldClass world)
        {
            this.world = world;
        }

        // --- SUNLIGHT ---

        public void InitializeSunlight(Chunk chunk)
        {
            // Simple top-down pass for a new chunk
            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    bool underSun = true;
                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType type = chunk.GetBlockType(x, y, z);
                        int opacity = BlockStats.GetOpacity(type);

                        if (underSun)
                        {
                            // Full sun
                            chunk.SetSunLight(x, y, z, 15);
                            if (opacity >= 15) underSun = false;
                        }
                        else
                        {
                            // Shadow
                            chunk.SetSunLight(x, y, z, 0);
                        }
                    }
                }
            }
        }

        // --- BLOCK LIGHT ---

        public void AddLightSource(Vector3i pos, int intensity)
        {
            world.SetBlockLight(pos.X, pos.Y, pos.Z, intensity);
            lightQueue.Enqueue(pos);
            PropagateBlockLight();
        }

        public void RemoveLightSource(Vector3i pos)
        {
            int val = world.GetBlockLight(pos);
            world.SetBlockLight(pos.X, pos.Y, pos.Z, 0);
            removalQueue.Enqueue(pos);

            // Re-propagate neighbor lights after removal
            ProcessLightRemoval();
        }

        // Calculates lighting update after a block change
        public void UpdateLightAt(Vector3i pos)
        {
            // 1. Check if we placed a light source
            BlockType type = world.GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
            int emission = BlockStats.GetLightEmission(type);
            int currentBlockLight = world.GetBlockLight(pos);

            if (emission > 0)
            {
                if (currentBlockLight < emission)
                {
                    AddLightSource(pos, emission);
                }
            }
            else
            {
                // We placed a non-emitter, it might block light.
                // Or we broke a block, allowing light to flow.

                // For simplified implementation, we just grab neighbors and ask them to flow into us
                // Proper BFS would be needed for perfect removal, but we re-check surroundings
                ReflowAround(pos);
            }
        }

        private void ReflowAround(Vector3i pos)
        {
            // Add neighbors to propagation queue if they have light
            Vector3i[] neighbors = {
                pos + Vector3i.UnitX, pos - Vector3i.UnitX,
                pos + Vector3i.UnitY, pos - Vector3i.UnitY,
                pos + Vector3i.UnitZ, pos - Vector3i.UnitZ
            };

            foreach (var n in neighbors)
            {
                int l = world.GetBlockLight(n);
                if (l > 0) lightQueue.Enqueue(n);

                // Also check Sun Light
                int s = world.GetSunLight(n);
                if (s > 0) { /* TODO: Add sunlight queue logic similarly */ }
            }
            PropagateBlockLight();
        }

        private void PropagateBlockLight()
        {
            while (lightQueue.Count > 0)
            {
                Vector3i node = lightQueue.Dequeue();
                int lightLevel = world.GetBlockLight(node);

                if (lightLevel <= 0) continue;

                Vector3i[] neighbors = {
                    node + Vector3i.UnitX, node - Vector3i.UnitX,
                    node + Vector3i.UnitY, node - Vector3i.UnitY,
                    node + Vector3i.UnitZ, node - Vector3i.UnitZ
                };

                foreach (var neighbor in neighbors)
                {
                    BlockType type = world.GetBlock(new Vector3(neighbor.X, neighbor.Y, neighbor.Z));
                    int opacity = BlockStats.GetOpacity(type);

                    if (opacity >= 15) continue; // Solid wall

                    int neighborLevel = world.GetBlockLight(neighbor);
                    int newLevel = lightLevel - 1 - opacity; // Decrease light

                    if (newLevel > neighborLevel)
                    {
                        world.SetBlockLight(neighbor.X, neighbor.Y, neighbor.Z, newLevel);
                        lightQueue.Enqueue(neighbor);
                    }
                }
            }
        }

        private void ProcessLightRemoval()
        {
            // Simplified removal: Just zero out and let Reflow fill it back in
            // A perfect implementation requires a second BFS queue.
            // For this jam/task, strict perfection might be overkill, 
            // but let's do a basic clear.

            while (removalQueue.Count > 0)
            {
                Vector3i node = removalQueue.Dequeue();
                Vector3i[] neighbors = {
                    node + Vector3i.UnitX, node - Vector3i.UnitX,
                    node + Vector3i.UnitY, node - Vector3i.UnitY,
                    node + Vector3i.UnitZ, node - Vector3i.UnitZ
                };

                foreach (var n in neighbors)
                {
                    int neighborLevel = world.GetBlockLight(n);
                    if (neighborLevel > 0 && neighborLevel < 15) // Not a source
                    {
                        // Potentially supported by the removed block
                        world.SetBlockLight(n.X, n.Y, n.Z, 0);
                        removalQueue.Enqueue(n);
                    }
                    else if (neighborLevel >= 15)
                    {
                        // It's a source, add to propagation queue to refill area
                        lightQueue.Enqueue(n);
                    }
                }
            }
            PropagateBlockLight();
        }
    }
}