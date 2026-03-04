import numpy as np
from PIL import Image
import os

def generate_water_atlas(input_path="light_water.jpg", output_path="light_water.png", frames_count=6, target_size=32):
    if not os.path.exists(input_path):
        print(f"Бро, файл {input_path} не найден! Закинь его в папку со скриптом.")
        return

    print("1. Грузим картинку и обесцвечиваем (Grayscale)...")
    # Открываем и конвертируем в 'L' (черно-белый режим), чтобы потом красить шейдером
    img = Image.open(input_path).convert("L")

    print(f"2. Сжимаем этого 1000x1000 монстра до {target_size}x{target_size}...")
    # Используем LANCZOS для самого качественного ресайза без потери деталей
    img_small = img.resize((target_size, target_size), Image.Resampling.LANCZOS)
    img_array = np.array(img_small)

    frames =[]

    print(f"3. Подрубаем алгоритм генерации анимации ({frames_count} кадров)...")
    # --- СПЕЦИАЛЬНЫЙ АЛГОРИТМ РЯБИ ВОДЫ ---
    # Создаем сетку координат для каждого пикселя
    x = np.arange(target_size)
    y = np.arange(target_size)
    xx, yy = np.meshgrid(x, y)

    # Настройки воды (можешь поиграться с ними потом):
    amplitude = 1.2  # Сила волн (насколько пиксели будут "гулять")
    period = target_size / 2.0  # Длина волны

    for i in range(frames_count):
        # Вычисляем фазу анимации (чтобы первый и последний кадр идеально зациклились)
        phase = (i / frames_count) * 2 * np.pi

        # Искажаем координаты с помощью синуса и косинуса
        dx = amplitude * np.sin(2 * np.pi * (yy / period) + phase)
        dy = amplitude * np.cos(2 * np.pi * (xx / period) + phase)

        # Применяем новые координаты и зацикливаем края (через остаток от деления %), 
        # чтобы текстура осталась бесшовной
        new_xx = np.round(xx + dx).astype(int) % target_size
        new_yy = np.round(yy + dy).astype(int) % target_size

        # Собираем кадр
        frame_array = img_array[new_yy, new_xx]
        frames.append(Image.fromarray(frame_array, mode="L"))

    print("4. Собираем вертикальный атлас...")
    # Создаем пустой холст шириной 32 и высотой 32 * количество кадров
    atlas_width = target_size
    atlas_height = target_size * frames_count
    atlas = Image.new("L", (atlas_width, atlas_height))

    # Вклеиваем кадры один под другим
    for i, frame in enumerate(frames):
        atlas.paste(frame, (0, i * target_size))

    print("5. Сохраняем...")
    atlas.save(output_path)
    print(f"ГОТОВО! Забирай свой {output_path} 😎")

if __name__ == "__main__":
    # Вызываем функцию (будет 6 кадров по умолчанию, можешь поменять frames_count)
    generate_water_atlas(frames_count=6)