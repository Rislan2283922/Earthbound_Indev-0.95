import os

# Путь к папке со скриптами предметов
target_dir = r"C:\Users\Rb\source\repos\Earthbound\Earthbound\World\Blocks\Items"

# Словарь: "ИмяКласса": (Индекс_из_BlockType, "Отображаемое имя")
items = {
    # Дерево
    "WoodSwordItem": (36, "Wood Sword"),
    "WoodPickaxeItem": (37, "Wood Pickaxe"),
    "WoodShovelItem": (38, "Wood Shovel"),
    "WoodAxeItem": (39, "Wood Axe"),
    
    # Медь
    "CopperSwordItem": (71, "Copper Sword"),
    "CopperPickaxeItem": (72, "Copper Pickaxe"),
    "CopperShovelItem": (73, "Copper Shovel"),
    "CopperAxeItem": (74, "Copper Axe"),
    
    # Железо (Металл)
    "IronSwordItem": (76, "Iron Sword"),
    "IronPickaxeItem": (77, "Iron Pickaxe"),
    "IronShovelItem": (78, "Iron Shovel"),
    "IronAxeItem": (79, "Iron Axe"),
    "IronHoeItem": (80, "Iron Hoe"), # Единственная мотыга!
}

# Шаблон кода C# (вместо фигурных скобок используем свои маркеры)
template = """using System.Collections.Generic;
using OpenTK.Mathematics;

namespace EarthBound.World.Blocks
{
    public class [CLASS_NAME] : Block
    {
        public const int Index = [INDEX]; 
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsItem => true;
        public override string DisplayName => "[DISPLAY_NAME]";
        public override int LightEmission => 0;

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }
}
"""

# Убеждаемся, что папка существует
os.makedirs(target_dir, exist_ok=True)

# Генерируем файлы
for class_name, (index, display_name) in items.items():
    file_path = os.path.join(target_dir, f"{class_name}.cs")
    
    # Заменяем наши маркеры на реальные данные
    content = template.replace("[CLASS_NAME]", class_name)
    content = content.replace("[INDEX]", str(index))
    content = content.replace("[DISPLAY_NAME]", display_name)
    
    with open(file_path, "w", encoding="utf-8-sig") as f:
        f.write(content)
        
    print(f"[OK] Сгенерирован: {class_name}.cs (Index: {index})")

print("\nВсё готово! Классы обновлены.")