using EarthBound.Graphics;
using System;
using System.Linq;
using System.Reflection;

namespace EarthBound.World.Blocks
{
    public static class BlocksManager
    {
        public static Block[] Blocks = new Block[256];
        public static bool Initialized = false;

        public static void Initialize(TextureArray texArray)
        {
            if (Initialized) return;

            for (int i = 0; i < Blocks.Length; i++) Blocks[i] = new AirBlock();

            var blockTypes = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.IsSubclassOf(typeof(Block)) && !t.IsAbstract);

            foreach (Type type in blockTypes)
            {
                FieldInfo indexField = type.GetField("Index", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);

                if (indexField != null)
                {
                    int id = (int)indexField.GetValue(null);

                    if (id >= 0 && id < Blocks.Length)
                    {
                        Block block = (Block)Activator.CreateInstance(type);
                        block.BlockID = id; // <-- ФИКС НЕВИДИМЫХ БЛОКОВ
                        Blocks[id] = block;
                        block.Initialize(texArray);
                    }
                }
            }

            Initialized = true;
        }
        public static Block GetBlock(BlockType type) => Blocks[(int)type];
        public static Block GetBlock(int id)
        {
            if (id < 0 || id >= Blocks.Length) return Blocks[0];
            return Blocks[id];
        }
    }
}