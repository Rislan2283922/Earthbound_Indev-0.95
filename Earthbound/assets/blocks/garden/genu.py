import os
from PIL import Image, ImageEnhance

# Файлы
base_atlas = "wheat_atlas.png"
backup_atlas = "backup.png"
out_atlas = "wheat_atlas.png"

if not os.path.exists(base_atlas):
    print(f"Ошибка: {base_atlas} не найден!")
    exit()

# Делаем бэкап
if not os.path.exists(backup_atlas):
    os.rename(base_atlas, backup_atlas)
else:
    # Если бэкап уже есть, читаем из него
    pass 

img = Image.open(backup_atlas).convert("RGBA")
w, h = img.size

# Предполагаем, что кадр квадратный (зависит от высоты)
frame_w = h 
frames_count = w // frame_w

if frames_count != 8:
    print(f"Внимание: ожидалось 8 кадров, найдено {frames_count}. Скрипт может сработать криво.")

# Создаем финальное вертикальное полотно на 32 кадра (8 стадий * 4 уровня здоровья)
out_img = Image.new("RGBA", (frame_w, frame_w * frames_count * 4))

def tint_image(src, r_mult, g_mult, b_mult):
    data = src.getdata()
    new_data =[]
    for r, g, b, a in data:
        if a == 0:
            new_data.append((0, 0, 0, 0))
        else:
            # Применяем фильтр и затемняем
            new_r = int(r * r_mult)
            new_g = int(g * g_mult)
            new_b = int(b * b_mult)
            new_data.append((min(255, max(0, new_r)), min(255, max(0, new_g)), min(255, max(0, new_b)), a))
    res = Image.new("RGBA", src.size)
    res.putdata(new_data)
    return res

# 1. Уровень 0 (Здоровое растение) - просто копируем по кадрам вниз
for i in range(frames_count):
    frame = img.crop((i * frame_w, 0, (i + 1) * frame_w, h))
    out_img.paste(frame, (0, i * frame_w))

# 2. Уровень 1 (Слегка подсохшее - желтоватое)
img_lvl1 = tint_image(img, 1.1, 0.9, 0.4)
for i in range(frames_count):
    frame = img_lvl1.crop((i * frame_w, 0, (i + 1) * frame_w, h))
    out_img.paste(frame, (0, (frames_count + i) * frame_w))

# 3. Уровень 2 (Сильно высохшее - коричневое)
img_lvl2 = tint_image(img, 0.8, 0.6, 0.3)
for i in range(frames_count):
    frame = img_lvl2.crop((i * frame_w, 0, (i + 1) * frame_w, h))
    out_img.paste(frame, (0, (frames_count * 2 + i) * frame_w))

# 4. Уровень 3 (Мертвое - черное/темно-серое)
img_lvl3 = tint_image(img, 0.3, 0.3, 0.3)
for i in range(frames_count):
    frame = img_lvl3.crop((i * frame_w, 0, (i + 1) * frame_w, h))
    out_img.paste(frame, (0, (frames_count * 3 + i) * frame_w))

out_img.save(out_atlas)
print("Успешно сгенерирован 32-кадровый вертикальный wheat_atlas.png!")