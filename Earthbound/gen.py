from PIL import Image
import os

TOLERANCE = 0  # 0 = строго один цвет, можно поставить 2–5 если фон слегка шумный

def same_color(c1, c2, tol):
    return all(abs(c1[i] - c2[i]) <= tol for i in range(3))

for file in os.listdir("."):
    if not file.lower().endswith(".png"):
        continue

    img = Image.open(file).convert("RGBA")
    pixels = img.load()
    w, h = img.size

    bg_color = pixels[0, 0][:3]  # цвет фона (верхний левый)

    for y in range(h):
        for x in range(w):
            r, g, b, a = pixels[x, y]
            if same_color((r, g, b), bg_color, TOLERANCE):
                pixels[x, y] = (r, g, b, 0)  # делаем прозрачным

    img.save(file)
    print(f"✔ обработан: {file}")

print("Готово.")
