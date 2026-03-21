using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using EarthBound.World.Blocks;

namespace EarthBound.World
{
    public struct LightNode
    {
        public Vector3i Pos;
        public int Light;
        public LightNode(Vector3i pos, int light) { Pos = pos; Light = light; }
    }

    public class LightingEngine
    {
        private WorldClass world;
        private static readonly Vector3i[] dirs = {
            Vector3i.UnitX, -Vector3i.UnitX,
            Vector3i.UnitY, -Vector3i.UnitY,
            Vector3i.UnitZ, -Vector3i.UnitZ
        };

        // === œ”À€ œ¿Ãﬂ“»: —¡Œ–Ÿ»  Ã”—Œ–¿ ¡ŒÀ‹ÿ≈ Õ≈ ¡”ƒ≈“ ‘–»«»“‹ »√–” ===
        [ThreadStatic] private static Queue<Vector3i> ts_sunQ;
        [ThreadStatic] private static Queue<Vector3i> ts_blockQ;
        [ThreadStatic] private static Queue<LightNode> ts_sunRemQ; [ThreadStatic] private static Queue<LightNode> ts_blockRemQ;

        private void EnsureQueues()
        {
            if (ts_sunQ == null)
            {
                ts_sunQ = new Queue<Vector3i>(32768);
                ts_blockQ = new Queue<Vector3i>(32768);
                ts_sunRemQ = new Queue<LightNode>(8192);
                ts_blockRemQ = new Queue<LightNode>(8192);
            }
            ts_sunQ.Clear(); ts_blockQ.Clear(); ts_sunRemQ.Clear(); ts_blockRemQ.Clear();
        }

        public LightingEngine(WorldClass world)
        {
            this.world = world;
        }

        public void InitializeSunlight(Chunk chunk)
        {
            EnsureQueues();
            int cx = (int)chunk.Position.X;
            int cz = (int)chunk.Position.Z;

            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    int currentSun = 15;
                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType type = chunk.GetBlockType(x, y, z);
                        Block b = BlocksManager.GetBlock(type);

                        if (b.Opacity == 15) currentSun = 0;
                        else currentSun = Math.Max(0, currentSun - b.Opacity);

                        chunk.SetSunLight(x, y, z, currentSun);

                        if (currentSun > 0)
                            ts_sunQ.Enqueue(new Vector3i(cx + x, y, cz + z));

                        if (b.LightEmission > 0)
                        {
                            chunk.SetBlockLight(x, y, z, b.LightEmission);
                            ts_blockQ.Enqueue(new Vector3i(cx + x, y, cz + z));
                        }
                    }
                }
            }
            ProcessLightSpread(ts_sunQ, true);
            ProcessLightSpread(ts_blockQ, false);
        }

        public void UpdateLightAt(Vector3i pos)
        {
            EnsureQueues();
            ts_sunQ.Enqueue(pos);
            ts_blockQ.Enqueue(pos);
            ProcessLightSpread(ts_sunQ, true);
            ProcessLightSpread(ts_blockQ, false);
        }

        public void PropagateLightList(List<Vector3i> sunSources, List<Vector3i> blockSources)
        {
            EnsureQueues();
            for (int i = 0; i < sunSources.Count; i++) ts_sunQ.Enqueue(sunSources[i]);
            for (int i = 0; i < blockSources.Count; i++) ts_blockQ.Enqueue(blockSources[i]);
            ProcessLightSpread(ts_sunQ, true);
            ProcessLightSpread(ts_blockQ, false);
        }

        public void UpdateLightAt(Vector3i pos, BlockType oldType, byte oldLightData)
        {
            EnsureQueues();
            int oldSun = (oldLightData >> 4) & 0x0F;
            int oldBlock = oldLightData & 0x0F;

            BlockType newType = world.GetBlock(pos);
            Block newBlock = BlocksManager.GetBlock(newType);

            if (newBlock.Opacity == 15)
            {
                world.SetSunLight(pos.X, pos.Y, pos.Z, 0);
                ts_sunRemQ.Enqueue(new LightNode(pos, oldSun));

                if (oldSun == 15)
                {
                    Vector3i down = pos - Vector3i.UnitY;
                    while (down.Y >= 0 && world.GetSunLight(down.X, down.Y, down.Z) == 15)
                    {
                        world.SetSunLight(down.X, down.Y, down.Z, 0);
                        ts_sunRemQ.Enqueue(new LightNode(down, 15));
                        down.Y--;
                    }
                }
            }
            else
            {
                if (pos.Y == Chunk.HEIGHT - 1 || world.GetSunLight(pos.X, pos.Y + 1, pos.Z) == 15)
                {
                    world.SetSunLight(pos.X, pos.Y, pos.Z, 15);
                    ts_sunQ.Enqueue(pos);

                    Vector3i down = pos - Vector3i.UnitY;
                    while (down.Y >= 0)
                    {
                        Block dBlock = BlocksManager.GetBlock(world.GetBlock(down));
                        if (dBlock.Opacity == 15) break;
                        world.SetSunLight(down.X, down.Y, down.Z, 15);
                        ts_sunQ.Enqueue(down);
                        down.Y--;
                    }
                }
                else world.SetSunLight(pos.X, pos.Y, pos.Z, 0);
            }

            if (oldBlock > 0)
            {
                world.SetBlockLight(pos.X, pos.Y, pos.Z, 0);
                ts_blockRemQ.Enqueue(new LightNode(pos, oldBlock));
            }
            if (newBlock.LightEmission > 0)
            {
                world.SetBlockLight(pos.X, pos.Y, pos.Z, newBlock.LightEmission);
                ts_blockQ.Enqueue(pos);
            }

            ProcessLightRemoval(ts_sunRemQ, ts_sunQ, true);
            ProcessLightRemoval(ts_blockRemQ, ts_blockQ, false);

            if (newBlock.Opacity < 15)
            {
                foreach (var d in dirs)
                {
                    ts_sunQ.Enqueue(pos + d);
                    ts_blockQ.Enqueue(pos + d);
                }
            }

            ProcessLightSpread(ts_sunQ, true);
            ProcessLightSpread(ts_blockQ, false);
        }

        private void ProcessLightRemoval(Queue<LightNode> removeQueue, Queue<Vector3i> addQueue, bool isSun)
        {
            while (removeQueue.Count > 0)
            {
                LightNode node = removeQueue.Dequeue();
                foreach (var d in dirs)
                {
                    Vector3i nPos = node.Pos + d;
                    if (nPos.Y < 0 || nPos.Y >= Chunk.HEIGHT) continue;

                    int neighborLight = isSun ? world.GetSunLight(nPos.X, nPos.Y, nPos.Z) : world.GetBlockLight(nPos.X, nPos.Y, nPos.Z);

                    bool wasLitByUs = (neighborLight != 0 && neighborLight < node.Light);
                    if (isSun && d.Y == -1 && neighborLight == 15 && node.Light == 15) wasLitByUs = true;

                    if (wasLitByUs)
                    {
                        if (isSun) world.SetSunLight(nPos.X, nPos.Y, nPos.Z, 0);
                        else world.SetBlockLight(nPos.X, nPos.Y, nPos.Z, 0);
                        removeQueue.Enqueue(new LightNode(nPos, neighborLight));
                    }
                    else if (neighborLight >= node.Light) addQueue.Enqueue(nPos);
                }
            }
        }

        private void ProcessLightSpread(Queue<Vector3i> addQueue, bool isSun)
        {
            while (addQueue.Count > 0)
            {
                Vector3i pos = addQueue.Dequeue();
                int light = isSun ? world.GetSunLight(pos.X, pos.Y, pos.Z) : world.GetBlockLight(pos.X, pos.Y, pos.Z);

                foreach (var d in dirs)
                {
                    Vector3i nPos = pos + d;
                    if (nPos.Y < 0 || nPos.Y >= Chunk.HEIGHT) continue;

                    BlockType type = world.GetBlock(new Vector3(nPos.X, nPos.Y, nPos.Z));
                    Block block = BlocksManager.GetBlock(type);

                    int decrement = (isSun && d.Y == -1 && block.Opacity < 15) ? 0 : Math.Max(1, block.Opacity);
                    int newLight = light - decrement;
                    if (newLight <= 0) continue;

                    int neighborLight = isSun ? world.GetSunLight(nPos.X, nPos.Y, nPos.Z) : world.GetBlockLight(nPos.X, nPos.Y, nPos.Z);

                    if (newLight > neighborLight)
                    {
                        if (isSun) world.SetSunLight(nPos.X, nPos.Y, nPos.Z, newLight);
                        else world.SetBlockLight(nPos.X, nPos.Y, nPos.Z, newLight);
                        addQueue.Enqueue(nPos);
                    }
                }
            }
        }
    }
}