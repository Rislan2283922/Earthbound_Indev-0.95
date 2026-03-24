import os
import random
from PIL import Image, ImageDraw

def draw_blade(draw, start_x, is_top, depth):
    """
    Рисует одну травинку.
    depth: глубина (0 - задний план, 1 - средний, 2 - передний). Влияет на цвет.
    """
    # Подбираем оттенки зеленого в зависимости от глубины (для объема)
    if depth == 0:
        base_color = (random.randint(10, 30), random.randint(60, 100), random.randint(10, 30), 255)
    elif depth == 1:
        base_color = (random.randint(20, 40), random.randint(100, 150), random.randint(20, 40), 255)
    else:
        base_color = (random.randint(40, 70), random.randint(140, 200), random.randint(40, 70), 255)

    # Цвета для теней и бликов (детализация)
    highlight = (min(255, base_color[0] + 30), min(255, base_color[1] + 40), min(255, base_color[2] + 30), 255)
    shadow = (max(0, base_color[0] - 20), max(0, base_color[1] - 30), max(0, base_color[2] - 20), 255)

    x = float(start_x)
    start_y = 31

    if is_top:
        # Для верхней части (U) травинки заканчиваются случайным образом, не доходя до самого верха
        end_y = random.randint(4, 20)
        width = random.randint(1, 3) if depth > 0 else 1
    else:
        # Для нижней части (D) многие травинки прорастают до самого верха (y=0), чтобы соединяться с U
        end_y = random.randint(-10, 5) if depth > 0 else random.randint(10, 25)
        width = random.randint(2, 4) if depth > 0 else random.randint(1, 2)

    # Задаем случайный наклон травинки
    dx = random.uniform(-0.6, 0.6)

    for y in range(start_y, end_y - 1, -1):
        if y < 0 or y > 31:
            x += dx
            continue

        current_width = width
        
        # Сужение травинки к верхушке (особенно для верхней части U)
        if is_top:
            total_length = start_y - end_y
            progress = (start_y - y) / total_length if total_length != 0 else 1
            if progress > 0.6:
                current_width = max(1, width - 1)
            if progress > 0.85:
                current_width = 1

        # Отрисовка пикселей травинки по ширине
        for wx in range(int(x), int(x) + current_width):
            if 0 <= wx < 32:
                # Добавляем пиксельный шум для детализации
                noise = random.random()
                if noise < 0.2:
                    draw.point((wx, y), fill=shadow)
                elif noise > 0.85:
                    draw.point((wx, y), fill=highlight)
                else:
                    draw.point((wx, y), fill=base_color)

        # Естественное искривление во время роста
        dx += random.uniform(-0.15, 0.15)
        dx = max(-1.2, min(1.2, dx)) # Ограничиваем сильный изгиб
        x += dx

def generate_texture(filepath, is_top):
    # Создаем прозрачное изображение 32x32
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # Рисуем в 3 слоя для объемности: задний, средний и передний план
    for depth in range(3):
        # Количество травинок на слой
        num_blades = random.randint(4, 8) if depth < 2 else random.randint(2, 5)
        
        for _ in range(num_blades):
            start_x = random.randint(0, 31)
            draw_blade(draw, start_x, is_top, depth)

    # Дополнительная мелкая поросль только для нижней части (у самой земли)
    if not is_top:
        for _ in range(10):
            draw_blade(draw, random.randint(0, 31), is_top=True, depth=0) # Как бы короткие ростки

    img.save(filepath)
    print(f"Сохранено: {filepath}")

def main():
    folder_name = "grass"
    
    # Создаем папку grass, если её нет
    os.makedirs(folder_name, exist_ok=True)

    print("Генерируем нижнюю часть травы (Down)...")
    for i in range(1, 9): # от 1 до 8
        filename = f"tall_grass_D_{i:02d}.png" # :02d делает формат с нулем спереди (01, 02)
        filepath = os.path.join(folder_name, filename)
        generate_texture(filepath, is_top=False)

    print("\nГенерируем верхнюю часть травы (Up)...")
    for i in range(1, 6): # от 1 до 5
        filename = f"tall_grass_U_{i:02d}.png"
        filepath = os.path.join(folder_name, filename)
        generate_texture(filepath, is_top=True)

    print("\nГотово! Все текстурки ждут тебя в папке 'grass'.")

if __name__ == "__main__":
    main()