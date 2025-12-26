using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    internal class LightingEngine
    {
        private WorldClass world;

        // Queues for Block Light
        private Queue<Vector3i> blockLightQueue = new Queue<Vector3i>();
        private Queue<LightNode> blockLightRemovalQueue = new Queue<LightNode>();

        // Queues for Sun Light
        private Queue<Vector3i> sunLightQueue = new Queue<Vector3i>();
        private Queue<LightNode> sunLightRemovalQueue = new Queue<LightNode>();

        private struct LightNode
        {
            public Vector3i Pos;
            public int Val;
            public LightNode(Vector3i p, int v) { Pos = p; Val = v; }
        }

        public LightingEngine(WorldClass world)
        {
            this.world = world;
        }

        // --- INITIALIZATION (Updated for better shadows) ---
        public void InitializeSunlight(Chunk chunk)
        {
            // 1. Vertical Pass (The "Rain" logic)
            // Light falls from top to bottom.
            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    int currentLight = 15; // Start with full sun at the top of the world

                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType type = chunk.GetBlockType(x, y, z);
                        int opacity = EarthBound.World.Blocks.BlocksManager.GetBlock(type).Opacity;


                        // Decrease light by opacity
                        // Air (0) -> remains 15
                        // Leaves (2) -> drops to 13
                        // Stone (15) -> drops to 0 immediately

                        if (opacity > 0)
                        {
                            currentLight -= opacity;
                            if (currentLight < 0) currentLight = 0;
                        }

                        chunk.SetSunLight(x, y, z, currentLight);

                        // If we still have some light (but not full), or we just hit a block that stopped the light,
                        // add to queue to spread into adjacent caves/shadows.
                        if (currentLight < 15 && currentLight > 0)
                        {
                            int wx = (int)chunk.Position.X + x;
                            int wz = (int)chunk.Position.Z + z;
                            sunLightQueue.Enqueue(new Vector3i(wx, y, wz));
                        }
                    }
                }
            }

            // 2. Propagation Pass (Spreading light into caves sideways)
            PropagateSunLight();
        }

        // --- MAIN UPDATE METHOD ---
        public void UpdateLightAt(Vector3i pos)
        {
            BlockType type = world.GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
            int opacity = EarthBound.World.Blocks.BlocksManager.GetBlock(type).Opacity;
            int emission = EarthBound.World.Blocks.BlocksManager.GetBlock(type).LightEmission;

            // === 1. BLOCK LIGHT ===
            int oldBlockLight = world.GetBlockLight(pos.X, pos.Y, pos.Z);
            world.SetBlockLight(pos.X, pos.Y, pos.Z, 0);
            blockLightRemovalQueue.Enqueue(new LightNode(pos, oldBlockLight));
            ProcessBlockLightRemoval();

            if (emission > 0)
            {
                world.SetBlockLight(pos.X, pos.Y, pos.Z, emission);
                blockLightQueue.Enqueue(pos);
            }
            PropagateBlockLight();

            // === 2. SUN LIGHT ===
            int oldSunLight = world.GetSunLight(pos.X, pos.Y, pos.Z);
            world.SetSunLight(pos.X, pos.Y, pos.Z, 0);
            sunLightRemovalQueue.Enqueue(new LightNode(pos, oldSunLight));
            ProcessSunLightRemoval();

            // If we broke a block, allow sunlight to fall down
            if (opacity == 0)
            {
                int valAbove = world.GetSunLight(pos.X, pos.Y + 1, pos.Z);
                if (valAbove > 0)
                {
                    world.SetSunLight(pos.X, pos.Y, pos.Z, valAbove); // Air doesn't decay sun
                    sunLightQueue.Enqueue(pos);
                }
            }
            PropagateSunLight();
        }

        // ================= BLOCK LIGHT LOGIC =================

        private void ProcessBlockLightRemoval()
        {
            while (blockLightRemovalQueue.Count > 0)
            {
                LightNode node = blockLightRemovalQueue.Dequeue();
                Vector3i pos = node.Pos;
                int val = node.Val;

                Vector3i[] neighbors = GetNeighbors(pos);
                foreach (Vector3i n in neighbors)
                {
                    int neighborLevel = world.GetBlockLight(n.X, n.Y, n.Z);
                    if (neighborLevel == 0) continue;

                    if (neighborLevel < val)
                    {
                        world.SetBlockLight(n.X, n.Y, n.Z, 0);
                        blockLightRemovalQueue.Enqueue(new LightNode(n, neighborLevel));
                    }
                    else if (neighborLevel >= val)
                    {
                        blockLightQueue.Enqueue(n);
                    }
                }
            }
        }

        private void PropagateBlockLight()
        {
            while (blockLightQueue.Count > 0)
            {
                Vector3i pos = blockLightQueue.Dequeue();
                int val = world.GetBlockLight(pos.X, pos.Y, pos.Z);

                Vector3i[] neighbors = GetNeighbors(pos);
                foreach (Vector3i n in neighbors)
                {
                    BlockType nType = world.GetBlock(new Vector3(n.X, n.Y, n.Z));
                    int opacity = EarthBound.World.Blocks.BlocksManager.GetBlock(type).Opacity;
                    if (opacity >= 15) continue;

                    int expectedVal = val - 1 - opacity;
                    int currentNVal = world.GetBlockLight(n.X, n.Y, n.Z);

                    if (currentNVal < expectedVal && expectedVal > 0)
                    {
                        world.SetBlockLight(n.X, n.Y, n.Z, expectedVal);
                        blockLightQueue.Enqueue(n);
                    }
                }
            }
        }

        // ================= SUN LIGHT LOGIC =================

        private void ProcessSunLightRemoval()
        {
            while (sunLightRemovalQueue.Count > 0)
            {
                LightNode node = sunLightRemovalQueue.Dequeue();
                Vector3i pos = node.Pos;
                int val = node.Val;

                Vector3i[] neighbors = GetNeighbors(pos);
                foreach (Vector3i n in neighbors)
                {
                    int neighborLevel = world.GetSunLight(n.X, n.Y, n.Z);
                    if (neighborLevel == 0) continue;

                    // If neighbor is derived from us (lesser light) OR it's a vertical column (equal 15)
                    if (neighborLevel < val || (val == 15 && neighborLevel == 15 && n.Y < pos.Y))
                    {
                        world.SetSunLight(n.X, n.Y, n.Z, 0);
                        sunLightRemovalQueue.Enqueue(new LightNode(n, neighborLevel));
                    }
                    else if (neighborLevel >= val)
                    {
                        sunLightQueue.Enqueue(n);
                    }
                }
            }
        }

        private void PropagateSunLight()
        {
            while (sunLightQueue.Count > 0)
            {
                Vector3i pos = sunLightQueue.Dequeue();
                int val = world.GetSunLight(pos.X, pos.Y, pos.Z);

                Vector3i[] neighbors = GetNeighbors(pos);
                foreach (Vector3i n in neighbors)
                {
                    BlockType nType = world.GetBlock(new Vector3(n.X, n.Y, n.Z));
                    int opacity = EarthBound.World.Blocks.BlocksManager.GetBlock(type).Opacity;
                    if (opacity >= 15) continue;

                    int currentNVal = world.GetSunLight(n.X, n.Y, n.Z);
                    int expectedVal = val - 1 - opacity;

                    // Vertical Rule: Sunlight doesn't decay going DOWN if passing through AIR (opacity 0)
                    if (n.Y == pos.Y - 1 && opacity == 0 && val == 15)
                    {
                        expectedVal = 15;
                    }

                    if (currentNVal < expectedVal && expectedVal > 0)
                    {
                        world.SetSunLight(n.X, n.Y, n.Z, expectedVal);
                        sunLightQueue.Enqueue(n);
                    }
                }
            }
        }

        private Vector3i[] GetNeighbors(Vector3i pos)
        {
            return new Vector3i[]
            {
                pos + Vector3i.UnitX, pos - Vector3i.UnitX,
                pos + Vector3i.UnitY, pos - Vector3i.UnitY,
                pos + Vector3i.UnitZ, pos - Vector3i.UnitZ
            };
        }
    }
}