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

        public LightingEngine(WorldClass world)
        {
            this.world = world;
        }

        // Вызывается при генерации чанка
        public void InitializeSunlight(Chunk chunk)
        {
            Queue<Vector3i> sunSpread = new Queue<Vector3i>();
            Queue<Vector3i> blockSpread = new Queue<Vector3i>();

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

                        // Если блок плотный (Opacity = 15), свет солнца обрывается
                        if (b.Opacity == 15) currentSun = 0;
                        else currentSun = Math.Max(0, currentSun - b.Opacity);

                        chunk.SetSunLight(x, y, z, currentSun);

                        if (currentSun > 0)
                            sunSpread.Enqueue(new Vector3i(cx + x, y, cz + z));

                        if (b.LightEmission > 0)
                        {
                            chunk.SetBlockLight(x, y, z, b.LightEmission);
                            blockSpread.Enqueue(new Vector3i(cx + x, y, cz + z));
                        }
                    }
                }
            }

            ProcessLightSpread(sunSpread, true);
            ProcessLightSpread(blockSpread, false);
        }

        // Перегрузка для сшивания границ чанков
        public void UpdateLightAt(Vector3i pos)
        {
            Queue<Vector3i> sunQ = new Queue<Vector3i>();
            Queue<Vector3i> blockQ = new Queue<Vector3i>();
            sunQ.Enqueue(pos);
            blockQ.Enqueue(pos);
            ProcessLightSpread(sunQ, true);
            ProcessLightSpread(blockQ, false);
        }

        // Главный метод при УСТАНОВКЕ или РАЗРУШЕНИИ блока
        public void UpdateLightAt(Vector3i pos, BlockType oldType, byte oldLightData)
        {
            int oldSun = (oldLightData >> 4) & 0x0F;
            int oldBlock = oldLightData & 0x0F;

            BlockType newType = world.GetBlock(pos);
            Block newBlock = BlocksManager.GetBlock(newType);

            Queue<LightNode> sunRem = new Queue<LightNode>();
            Queue<Vector3i> sunAdd = new Queue<Vector3i>();

            Queue<LightNode> blockRem = new Queue<LightNode>();
            Queue<Vector3i> blockAdd = new Queue<Vector3i>();

            // --- СОЛНЕЧНЫЙ СВЕТ ---
            if (newBlock.Opacity == 15) // Поставили твердый блок -> нужно создать тень
            {
                world.SetSunLight(pos.X, pos.Y, pos.Z, 0);
                sunRem.Enqueue(new LightNode(pos, oldSun));

                // Если перекрыли прямой луч света с неба, пускаем тень вниз
                if (oldSun == 15)
                {
                    Vector3i down = pos - Vector3i.UnitY;
                    while (down.Y >= 0 && world.GetSunLight(down.X, down.Y, down.Z) == 15)
                    {
                        world.SetSunLight(down.X, down.Y, down.Z, 0);
                        sunRem.Enqueue(new LightNode(down, 15));
                        down.Y--;
                    }
                }
            }
            else // Сломали блок -> пускаем свет
            {
                if (pos.Y == Chunk.HEIGHT - 1 || world.GetSunLight(pos.X, pos.Y + 1, pos.Z) == 15)
                {
                    world.SetSunLight(pos.X, pos.Y, pos.Z, 15);
                    sunAdd.Enqueue(pos);

                    // Пускаем прямой луч вниз
                    Vector3i down = pos - Vector3i.UnitY;
                    while (down.Y >= 0)
                    {
                        Block dBlock = BlocksManager.GetBlock(world.GetBlock(down));
                        if (dBlock.Opacity == 15) break;
                        world.SetSunLight(down.X, down.Y, down.Z, 15);
                        sunAdd.Enqueue(down);
                        down.Y--;
                    }
                }
                else
                {
                    world.SetSunLight(pos.X, pos.Y, pos.Z, 0);
                }
            }

            // --- СВЕТ ОТ БЛОКОВ (Факелы) ---
            if (oldBlock > 0)
            {
                world.SetBlockLight(pos.X, pos.Y, pos.Z, 0);
                blockRem.Enqueue(new LightNode(pos, oldBlock));
            }
            if (newBlock.LightEmission > 0)
            {
                world.SetBlockLight(pos.X, pos.Y, pos.Z, newBlock.LightEmission);
                blockAdd.Enqueue(pos);
            }

            // Запускаем удаление (оно само найдет края тени и добавит их в AddQueue)
            ProcessLightRemoval(sunRem, sunAdd, true);
            ProcessLightRemoval(blockRem, blockAdd, false);

            // Если блок стал прозрачным, затягиваем свет от соседей
            if (newBlock.Opacity < 15)
            {
                foreach (var d in dirs)
                {
                    sunAdd.Enqueue(pos + d);
                    blockAdd.Enqueue(pos + d);
                }
            }

            // Запускаем заливку светом
            ProcessLightSpread(sunAdd, true);
            ProcessLightSpread(blockAdd, false);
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

                    // Условие: если соседний свет меньше нашего, значит он светился от нас (мы его гасим).
                    // Для солнца прямой луч вниз (15 -> 15) тоже считается.
                    bool wasLitByUs = (neighborLight != 0 && neighborLight < node.Light);
                    if (isSun && d.Y == -1 && neighborLight == 15 && node.Light == 15) wasLitByUs = true;

                    if (wasLitByUs)
                    {
                        if (isSun) world.SetSunLight(nPos.X, nPos.Y, nPos.Z, 0);
                        else world.SetBlockLight(nPos.X, nPos.Y, nPos.Z, 0);

                        removeQueue.Enqueue(new LightNode(nPos, neighborLight));
                    }
                    else if (neighborLight >= node.Light)
                    {
                        // Сосед светится сам по себе, добавляем его в очередь, чтобы он осветил образовавшуюся тень
                        addQueue.Enqueue(nPos);
                    }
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

                    // Свет не затухает, если это солнце и оно падает вертикально вниз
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

        // МАССОВОЕ распространение света (для границ чанков)
        public void PropagateLightList(List<Vector3i> sunSources, List<Vector3i> blockSources)
        {
            Queue<Vector3i> sunQ = new Queue<Vector3i>(sunSources);
            Queue<Vector3i> blockQ = new Queue<Vector3i>(blockSources);
            ProcessLightSpread(sunQ, true);
            ProcessLightSpread(blockQ, false);
        }
    }
}