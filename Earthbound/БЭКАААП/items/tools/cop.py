import os
import random
from PIL import Image

def create_burning_bucket():
    # Твой путь к папке
    folder_path = r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\items\tools"
    
    input_file = os.path.join(folder_path, "wooden_bucket.png")
    # Назовем файл burning_wooden_bucket, так как оно в процессе горения
    output_file = os.path.join(folder_path, "burning_wooden_bucket.png")

    if not os.path.exists(input_file):
        print(f"Ошибка: Файл {input_file} не найден!")
        return

    try:
        img = Image.open(input_file).convert("RGBA")
        pixels = img.load()

        width, height = img.size

        # Палитра огня (красный, оранжевый, желтый, темно-бордовый)
        fire_colors =[
            (255, 215, 0),  # Желтый (самый горячий)
            (255, 140, 0),  # Оранжевый
            (255, 69, 0),   # Красно-оранжевый
            (205, 30, 0)    # Темно-красный (тлеющий)
        ]

        for y in range(height):
            for x in range(width):
                r, g, b, a = pixels[x, y]

                # Работаем только с непрозрачными пикселями (само ведро)
                if a > 0:
                    # Проверяем, черная ли это обводка (ее оставляем как есть, чтобы ведро не теряло форму)
                    is_outline = r < 40 and g < 40 and b < 40
                    
                    # Проверяем, железный ли это ободок (серый цвет, RGB примерно равны)
                    is_iron = abs(r - g) < 20 and abs(g - b) < 20 and r > 60

                    if is_outline:
                        continue

                    if is_iron:
                        # Железо раскаляется от лавы! Делаем его тускло-красным/бордовым
                        new_r = min(255, r + 80) # Добавляем красного
                        new_g = int(g * 0.4)     # Убираем зеленый
                        new_b = int(b * 0.3)     # Убираем синий
                        pixels[x, y] = (new_r, new_g, new_b, a)
                    else:
                        # Это дерево. Оно должно гореть!
                        # Делаем 40% шанс, что кусок дерева превратится в яркий огонь/лаву
                        chance_to_burn = random.random()
                        
                        if chance_to_burn < 0.40:
                            # Берем случайный цвет огня из нашей палитры
                            fire_c = random.choice(fire_colors)
                            pixels[x, y] = (fire_c[0], fire_c[1], fire_c[2], a)
                        else:
                            # Остальные 60% дерева - это сильно обугленные, черные куски (уголь)
                            pixels[x, y] = (int(r * 0.2), int(g * 0.1), int(b * 0.1), a)

        img.save(output_file)
        print(f"Успех! Пылающее ведро сохранено тут:\n{output_file}")

    except Exception as e:
        print(f"Произошла ошибка: {e}")

if __name__ == "__main__":
    create_burning_bucket()