import os

# Настройки путей
BASE_DIR = os.path.join("World", "Blocks", "Generated")
BLOCKS_DIR = os.path.join(BASE_DIR, "Blocks")
ITEMS_DIR = os.path.join(BASE_DIR, "Items")

# Убедимся, что папки существуют
os.makedirs(BLOCKS_DIR, exist_ok=True)
os.makedirs(ITEMS_DIR, exist_ok=True)

# --- ШАБЛОНЫ C# КОДА ---

TEMPLATE_STANDARD = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{{
    public class {ClassName} : Block
    {{
        public const int Index = {ID};
        
        public override string DisplayName => "{NiceName}";
        public override string SoundCategory => "{Sound}";
        public override float Hardness => {Hardness}f;
        public override bool IsFlammable => {Flammable};
        public override int LightEmission => {Light};
        public override bool IsTransparent => {Transparent};
    }}
}}
"""

TEMPLATE_FLUID = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{{
    public class {ClassName} : Block
    {{
        public const int Index = {ID};

        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string DisplayName => "{NiceName}";
        public override string SoundCategory => "water";
        public override float Hardness => 100f;
        public override int LightEmission => {Light};

        protected override bool ShouldDrawFace(Block neighbor)
        {{
            if (neighbor.GetType() == this.GetType()) return false;
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }}

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {{
            ChunkBlock me = chunk.GetChunkBlockData(localPos.X, localPos.Y, localPos.Z);
            float drop = (me.Data > 0 && me.Data < 8) ? me.Data * 0.1f : 0.0f;

            CheckFluidFace(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.TOP, localPos, worldPos, new Vector3i(0, 1, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world, drop);
        }}

        private void CheckFluidFace(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i off, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, WorldClass world, float drop)
        {{
            int nx = localPos.X + off.X;
            int ny = localPos.Y + off.Y;
            int nz = localPos.Z + off.Z;
            BlockType nt;
            if (nx >= 0 && nx < Chunk.SIZE && ny >= 0 && ny < Chunk.HEIGHT && nz >= 0 && nz < Chunk.SIZE)
                nt = chunk.GetChunkBlockData(nx, ny, nz).Type;
            else
                nt = world.GetBlock(worldPos + new Vector3(off.X, off.Y, off.Z));

            if (nt != (BlockType)Index && (BlocksManager.GetBlock(nt).IsTransparent || !BlocksManager.GetBlock(nt).IsSolid))
            {{
                var raw = FaceDataRaw.rawVertexData[face];
                int layer = GetTextureLayer(face, 0);
                Vector3 tint = (Index == 12) ? new Vector3(0.3f, 0.5f, 0.9f) : Vector3.One;
                
                Vector3 nw = worldPos + new Vector3(off.X, off.Y, off.Z);
                int sunL = world.GetSunLight((int)nw.X, (int)nw.Y, (int)nw.Z);
                int blockL = world.GetBlockLight((int)nw.X, (int)nw.Y, (int)nw.Z);
                if (LightEmission > 0) blockL = 15;

                foreach (var v in raw)
                {{
                    float vy = v.Y;
                    if (vy > 0) vy -= drop;
                    verts.Add(new Vector3(v.X, vy, v.Z) + worldPos);
                }}
                uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
                uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
                for (int i = 0; i < 4; i++) {{ colors.Add(tint); lights.Add(new Vector2(sunL, blockL)); }}
            }}
        }}
    }}
}}
"""

TEMPLATE_PLANT = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{{
    public class {ClassName} : Block
    {{
        public const int Index = {ID};
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string DisplayName => "{NiceName}";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.0f;
        public override int LightEmission => {Light};
        public override bool IsFlammable => {Flammable};

        public override AABB GetBoundingBox(byte data)
        {{
            return new AABB(new Vector3(-0.2f, -0.5f, -0.2f), new Vector3(0.2f, 0.1f, 0.2f));
        }}

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {{
            int layer = GetTextureLayer(Faces.FRONT, 0);
            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            if (LightEmission > 0) blockL = 15;

            Vector3 center = worldPos;
            float off = 0.35f;

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, -0.5f, -off), center + new Vector3(off, -0.5f, off),
                center + new Vector3(off, 0.5f, off), center + new Vector3(-off, 0.5f, -off),
                layer, Vector3.One, new Vector2(sunL, blockL));

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, -0.5f, off), center + new Vector3(off, -0.5f, -off),
                center + new Vector3(off, 0.5f, -off), center + new Vector3(-off, 0.5f, off),
                layer, Vector3.One, new Vector2(sunL, blockL));
        }}

        private void AddQuad(List<Vector3> v, List<Vector3> uv, List<Vector3> c, List<Vector2> l, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, int layer, Vector3 col, Vector2 light)
        {{
            v.Add(p1); v.Add(p2); v.Add(p3); v.Add(p4);
            uv.Add(new Vector3(0, 0, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) {{ c.Add(col); l.Add(light); }}
            v.Add(p4); v.Add(p3); v.Add(p2); v.Add(p1);
            uv.Add(new Vector3(0, 1, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(0, 0, layer));
            for (int i = 0; i < 4; i++) {{ c.Add(col); l.Add(light); }}
        }}
    }}
}}
"""

TEMPLATE_ITEM = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{{
    public class {ClassName} : Block
    {{
        public const int Index = {ID};
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsItem => true;
        public override string DisplayName => "{NiceName}";
        public override int LightEmission => {Light};

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) 
        {{
            // Предметы не имеют геометрии в мире (как блоки)
        }}
    }}
}}
"""

TEMPLATE_STAIRS_BASE = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    // Базовый класс для всех ступенек
    public abstract class StairsBlock : Block
    {
        public override bool IsTransparent => true; // Чтобы видеть грани соседей
        public override bool IsSolid => true;

        // Кастомная генерация меша (L-форма)
        // Для простоты здесь рисуем ступеньку, направленную всегда на СЕВЕР (пока без вращения)
        // Геометрия: Нижняя плита (полный блок по X/Z, половина по Y) + Верхняя половина (полный X, половина Y, половина Z)
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            // 1. Нижняя плита (Bottom Slab) - Y от -0.5 до 0.0
            // Рисуем 6 граней, но верхнюю грань рисуем внутри "L"
            
            // Нижняя часть
            AddBox(verts, uvs, colors, lights, chunk, localPos, worldPos, world, 
                   new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.0f, 0.5f));

            // 2. Верхняя ступенька (Top Step) - Y от 0.0 до 0.5, Z от 0.0 до 0.5 (задняя часть)
            AddBox(verts, uvs, colors, lights, chunk, localPos, worldPos, world,
                   new Vector3(-0.5f, 0.0f, 0.0f), new Vector3(0.5f, 0.5f, 0.5f));
        }

        // Хелпер для рисования коробки
        private void AddBox(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
                            Chunk chunk, Vector3i localPos, Vector3 worldPos, WorldClass world, 
                            Vector3 min, Vector3 max)
        {
            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            Vector2 lightVec = new Vector2(sunL, blockL);

            // Front
            AddQuad(verts, uvs, colors, lights, Faces.FRONT, worldPos, min, max, lightVec, 
                new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, min.Y, max.Z), 
                new Vector3(max.X, max.Y, max.Z), new Vector3(min.X, max.Y, max.Z));
            
            // Back
            AddQuad(verts, uvs, colors, lights, Faces.BACK, worldPos, min, max, lightVec,
                new Vector3(max.X, min.Y, min.Z), new Vector3(min.X, min.Y, min.Z), 
                new Vector3(min.X, max.Y, min.Z), new Vector3(max.X, max.Y, min.Z));

            // Left
            AddQuad(verts, uvs, colors, lights, Faces.LEFT, worldPos, min, max, lightVec,
                new Vector3(min.X, min.Y, min.Z), new Vector3(min.X, min.Y, max.Z), 
                new Vector3(min.X, max.Y, max.Z), new Vector3(min.X, max.Y, min.Z));

            // Right
            AddQuad(verts, uvs, colors, lights, Faces.RIGHT, worldPos, min, max, lightVec,
                new Vector3(max.X, min.Y, max.Z), new Vector3(max.X, min.Y, min.Z), 
                new Vector3(max.X, max.Y, min.Z), new Vector3(max.X, max.Y, max.Z));

            // Top
            AddQuad(verts, uvs, colors, lights, Faces.TOP, worldPos, min, max, lightVec,
                new Vector3(min.X, max.Y, max.Z), new Vector3(max.X, max.Y, max.Z), 
                new Vector3(max.X, max.Y, min.Z), new Vector3(min.X, max.Y, min.Z));

            // Bottom
            AddQuad(verts, uvs, colors, lights, Faces.BOTTOM, worldPos, min, max, lightVec,
                new Vector3(min.X, min.Y, min.Z), new Vector3(max.X, min.Y, min.Z), 
                new Vector3(max.X, min.Y, max.Z), new Vector3(min.X, min.Y, max.Z));
        }

        private void AddQuad(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
                             Faces face, Vector3 worldPos, Vector3 boxMin, Vector3 boxMax, Vector2 light,
                             Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
        {
            int layer = GetTextureLayer(face, 0);
            
            verts.Add(bl + worldPos); verts.Add(br + worldPos);
            verts.Add(tr + worldPos); verts.Add(tl + worldPos);

            // Simple Box UV mapping (0-1)
            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));

            Vector3 col = Vector3.One;
            if(face != Faces.TOP) col *= 0.8f;
            if(face == Faces.BOTTOM) col *= 0.6f;

            for(int i=0; i<4; i++) { colors.Add(col); lights.Add(light); }
        }
    }
}
"""

TEMPLATE_STAIRS_IMPL = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{{
    public class {ClassName} : StairsBlock
    {{
        public const int Index = {ID};
        public override string DisplayName => "{NiceName}";
        public override string SoundCategory => "{Sound}";
        public override float Hardness => {Hardness}f;
        
        // Переопределяем получение текстуры, чтобы брать текстуру от родительского блока (например, от камня)
        // Для теста просто берем ID текстуры по ID этого блока, который мы добавим в TextureData.cs
    }}
}}
"""

TEMPLATE_GRASS = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class GrassBlock : Block
    {
        public const int Index = 2;
        public override string DisplayName => "Grass Block";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.6f;

        protected override void AddFaceGeometry(Faces face, Vector3 wPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            base.AddFaceGeometry(face, wPos, verts, uvs, colors, lights, chunk, localPos, world, nOff);
            Vector3 tint = Vector3.One;
            if (face == Faces.TOP) tint = world.GetBiomeColor(wPos.X, wPos.Z);
            else if (face != Faces.BOTTOM) tint = world.GetBiomeColor(wPos.X, wPos.Z) * 0.85f;
            else tint = new Vector3(0.5f);
            for (int i = 1; i <= 4; i++) colors[colors.Count - i] = tint;
        }
    }
}
"""

TEMPLATE_LEAVES = """using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class LeavesBlock : Block
    {
        public const int Index = 6;
        public override bool IsTransparent => true;
        public override string DisplayName => "Leaves";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.2f;
        public override bool IsFlammable => true;
        
        protected override void AddFaceGeometry(Faces face, Vector3 wPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            base.AddFaceGeometry(face, wPos, verts, uvs, colors, lights, chunk, localPos, world, nOff);
            Vector3 tint = world.GetBiomeColor(wPos.X, wPos.Z);
            for (int i = 1; i <= 4; i++) colors[colors.Count - i] *= tint;
        }
    }
}
"""

TEMPLATE_AIR = """using System.Collections.Generic;
using OpenTK.Mathematics;

namespace EarthBound.World.Blocks
{
    public class AirBlock : Block
    {
        public const int Index = 0;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string DisplayName => "Air";
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }
}
"""

# --- ДАННЫЕ БЛОКОВ ---

blocks_standard = [
    # ID, ClassName, NiceName, Sound, Hardness, Flammable, Light, Transparent
    (1, "DirtBlock", "Dirt", "grass", 0.5, "false", 0, "false"),
    (3, "StoneBlock", "Stone", "stone", 1.5, "false", 0, "false"),
    (4, "CobblestoneBlock", "Cobblestone", "stone", 2.0, "false", 0, "false"),
    (5, "LogBlock", "Log", "wood", 2.0, "true", 0, "false"),
    (7, "PlanksBlock", "Planks", "wood", 2.0, "true", 0, "false"),
    (8, "BedrockBlock", "Bedrock", "stone", -1.0, "false", 0, "false"),
    (9, "GravelBlock", "Gravel", "sand", 0.6, "false", 0, "false"),
    (10, "SandBlock", "Sand", "sand", 0.5, "false", 0, "false"),
    (11, "SandstoneBlock", "Sandstone", "stone", 0.8, "false", 0, "false"),
    (14, "IceBlock", "Ice", "ice", 0.5, "false", 0, "true"),
    (15, "SnowBlock", "Snow Block", "snow", 0.2, "false", 0, "false"),
    (17, "GoldOreBlock", "Gold Ore", "stone", 3.0, "false", 0, "false"),
    (18, "IronOreBlock", "Iron Ore", "stone", 3.0, "false", 0, "false"),
    (19, "CoalOreBlock", "Coal Ore", "stone", 3.0, "false", 0, "false"),
    (20, "DiamondOreBlock", "Diamond Ore", "stone", 3.0, "false", 0, "false"),
    (21, "GlassBlock", "Glass", "metal", 0.3, "false", 0, "true"),
    (22, "SpongeBlock", "Sponge", "grass", 0.6, "false", 0, "false"),
    (23, "MossyCobbleBlock", "Mossy Cobble", "stone", 2.0, "false", 0, "false"),
    (24, "ObsidianBlock", "Obsidian", "stone", 50.0, "false", 0, "false"),
    (25, "BricksBlock", "Bricks", "stone", 2.0, "false", 0, "false"),
    (26, "TNTBlock", "TNT", "wood", 0.0, "true", 0, "false"),
    (27, "BookshelfBlock", "Bookshelf", "wood", 1.5, "true", 0, "false"),
    (28, "WorkbenchBlock", "Workbench", "wood", 2.5, "true", 0, "false"),
    (29, "FurnaceBlock", "Furnace", "stone", 3.5, "false", 13, "false"),
]

blocks_fluid = [
    # ID, ClassName, NiceName, Light
    (12, "WaterBlock", "Water", 0),
    (13, "LavaBlock", "Lava", 15),
]

blocks_plants = [
    # ID, ClassName, NiceName, Light, Flammable
    (30, "DeadBushBlock", "Dead Bush", 0, "true"),
    (31, "FlowerRedBlock", "Rose", 0, "true"),
    (32, "FlowerYellowBlock", "Dandelion", 0, "true"),
    (33, "MushroomRedBlock", "Red Mushroom", 0, "true"),
    (34, "MushroomBrownBlock", "Brown Mushroom", 0, "true"),
    (40, "FireBlock", "Fire", 15, "false"),
]

blocks_items = [
    # ID, ClassName, NiceName, Light
    (35, "StickItem", "Stick", 0),
    (36, "WoodSwordItem", "Wood Sword", 0),
    (37, "WoodPickaxeItem", "Wood Pickaxe", 0),
    (38, "WoodShovelItem", "Wood Shovel", 0),
    (39, "WoodAxeItem", "Wood Axe", 0),
    (41, "LighterItem", "Lighter", 0),
    (42, "LighterOnItem", "Lighter (On)", 13),
]

blocks_stairs = [
    # ID, ClassName, NiceName, Sound, Hardness
    (50, "StoneStairsBlock", "Stone Stairs", "stone", 1.5),
    (51, "PlanksStairsBlock", "Planks Stairs", "wood", 2.0),
]

# --- ГЕНЕРАЦИЯ ФАЙЛОВ ---

def write_cs(path, content):
    with open(path, "w", encoding="utf-8") as f:
        f.write(content)
    print(f"Generated: {path}")

# 1. Base files
write_cs(os.path.join(BLOCKS_DIR, "AirBlock.cs"), TEMPLATE_AIR)
write_cs(os.path.join(BLOCKS_DIR, "GrassBlock.cs"), TEMPLATE_GRASS)
write_cs(os.path.join(BLOCKS_DIR, "LeavesBlock.cs"), TEMPLATE_LEAVES)
write_cs(os.path.join(BLOCKS_DIR, "StairsBase.cs"), TEMPLATE_STAIRS_BASE) # Base for stairs

# 2. Standard Blocks
for b in blocks_standard:
    code = TEMPLATE_STANDARD.format(ID=b[0], ClassName=b[1], NiceName=b[2], Sound=b[3], Hardness=b[4], Flammable=b[5], Light=b[6], Transparent=b[7])
    write_cs(os.path.join(BLOCKS_DIR, f"{b[1]}.cs"), code)

# 3. Fluids
for b in blocks_fluid:
    code = TEMPLATE_FLUID.format(ID=b[0], ClassName=b[1], NiceName=b[2], Light=b[3])
    write_cs(os.path.join(BLOCKS_DIR, f"{b[1]}.cs"), code)

# 4. Plants
for b in blocks_plants:
    code = TEMPLATE_PLANT.format(ID=b[0], ClassName=b[1], NiceName=b[2], Light=b[3], Flammable=b[4])
    write_cs(os.path.join(BLOCKS_DIR, f"{b[1]}.cs"), code)

# 5. Items
for b in blocks_items:
    code = TEMPLATE_ITEM.format(ID=b[0], ClassName=b[1], NiceName=b[2], Light=b[3])
    write_cs(os.path.join(ITEMS_DIR, f"{b[1]}.cs"), code)

# 6. Stairs Implementations
for b in blocks_stairs:
    code = TEMPLATE_STAIRS_IMPL.format(ID=b[0], ClassName=b[1], NiceName=b[2], Sound=b[3], Hardness=b[4])
    write_cs(os.path.join(BLOCKS_DIR, f"{b[1]}.cs"), code)

print("------------------------------------------------")
print("DONE! All block scripts generated in World/Blocks/Generated/")
print("PLEASE DELETE 'BlockImplementations.cs' NOW.")
print("Don't forget to update TextureData.cs to include textures for ID 50 and 51 (Stairs)!")