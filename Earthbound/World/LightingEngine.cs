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

        // --- INITIALIZATION (Called on chunk generation) ---
        public void InitializeSunlight(Chunk chunk)
        {
            // Initial skylight calculation: Raycast down for each column
            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    bool isSky = true;
                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType type = chunk.GetBlockType(x, y, z);
                        int opacity = BlockStats.GetOpacity(type);

                        if (isSky)
                        {
                            if (opacity > 0)
                            {
                                // Мы встретили препятствие (Листья, Вода, Земля)
                                isSky = false;

                                // Этот блок все еще получает 15 света (он на солнце),
                                // НО блок под ним уже не будет "Небом", а будет рассчитываться через распространение.
                                chunk.SetSunLight(x, y, z, 15);

                                // Добавляем в очередь распространения, чтобы свет "просочился" вниз
                                // (Например, сквозь листву свет пойдет с затуханием: 15 -> 13 -> 11...)
                                int worldX = (int)chunk.Position.X + x;
                                int worldZ = (int)chunk.Position.Z + z;
                                sunLightQueue.Enqueue(new Vector3i(worldX, y, worldZ));
                            }
                            else
                            {
                                // Воздух/Стекло под открытым небом = 15
                                chunk.SetSunLight(x, y, z, 15);
                            }
                        }
                        else
                        {
                            // Мы в тени/пещере - пока ставим 0, потом Propagate заполнит
                            chunk.SetSunLight(x, y, z, 0);
                        }
                    }
                }
            }
            // After setting initial values, propagate sideways and downwards
            PropagateSunLight();
        }

        // --- MAIN UPDATE METHOD ---
        // Call this when a block changes (placed or broken)
        public void UpdateLightAt(Vector3i pos)
        {
            BlockType type = world.GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
            int opacity = BlockStats.GetOpacity(type);
            int emission = BlockStats.GetLightEmission(type);

            // 1. Handle Block Light (Torches, Lava)
            int oldBlockLight = world.GetBlockLight(pos.X, pos.Y, pos.Z);

            // Remove old light first
            world.SetBlockLight(pos.X, pos.Y, pos.Z, 0);
            blockLightRemovalQueue.Enqueue(new LightNode(pos, oldBlockLight));
            ProcessBlockLightRemoval();

            // If it emits light, add it as a source
            if (emission > 0)
            {
                world.SetBlockLight(pos.X, pos.Y, pos.Z, emission);
                blockLightQueue.Enqueue(pos);
            }

            PropagateBlockLight();

            // 2. Handle Sun Light
            int oldSunLight = world.GetSunLight(pos.X, pos.Y, pos.Z);

            // Remove old sunlight
            world.SetSunLight(pos.X, pos.Y, pos.Z, 0);
            sunLightRemovalQueue.Enqueue(new LightNode(pos, oldSunLight));
            ProcessSunLightRemoval();

            // If the block is transparent, it might let sunlight through from above
            if (opacity == 0)
            {
                // Check block above
                int valAbove = world.GetSunLight(pos.X, pos.Y + 1, pos.Z);
                if (valAbove == 15)
                {
                    // Special case: Direct vertical sunlight
                    // Propagate 15 downwards immediately until we hit something
                    for (int y = pos.Y; y >= 0; y--)
                    {
                        BlockType tDown = world.GetBlock(new Vector3(pos.X, y, pos.Z));
                        if (BlockStats.GetOpacity(tDown) > 0) break;

                        world.SetSunLight(pos.X, y, pos.Z, 15);
                        sunLightQueue.Enqueue(new Vector3i(pos.X, y, pos.Z));
                    }
                }
                else if (valAbove > 0)
                {
                    // Regular propagation from above
                    world.SetSunLight(pos.X, pos.Y, pos.Z, valAbove - 1);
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
                        // This neighbor was powered by us, turn it off and queue removal
                        world.SetBlockLight(n.X, n.Y, n.Z, 0);
                        blockLightRemovalQueue.Enqueue(new LightNode(n, neighborLevel));
                    }
                    else if (neighborLevel >= val)
                    {
                        // This neighbor is a separate source or brighter path, add to spread queue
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
                    int opacity = BlockStats.GetOpacity(nType);

                    if (opacity >= 15) continue; // Solid block

                    int currentNVal = world.GetBlockLight(n.X, n.Y, n.Z);
                    int expectedVal = val - 1 - opacity; // Light decay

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

                    // If neighbor was darker (derived from us) OR 15 but we are 15 (vertical column break)
                    if (neighborLevel < val || (val == 15 && neighborLevel == 15))
                    {
                        // Special check for vertical sun columns:
                        // If neighbor is 15, we only remove if it's BELOW us (y-1) or we are blocking the sky.
                        // But simplified: Just remove and let the queue refill if valid.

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
                    int opacity = BlockStats.GetOpacity(nType);
                    if (opacity >= 15) continue;

                    int currentNVal = world.GetSunLight(n.X, n.Y, n.Z);

                    // Downward flow is special for sun: no decay if opacity is 0
                    int expectedVal = val - 1 - opacity;

                    // Vertical non-decay logic for Sunlight
                    if (val == 15 && n.Y == pos.Y - 1 && opacity == 0)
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