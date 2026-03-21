import numpy as np
from PIL import Image

def generate_fractal_noise(shape, base_scale, octaves=5, persistence=0.5):
    """Генерация фрактального шума для создания реалистичной поверхности"""
    noise = np.zeros(shape)
    scale = base_scale
    amp = 1.0
    max_amp = 0.0
    
    for _ in range(octaves):
        # Вычисляем размер сетки для текущей октавы
        w = max(1, int(shape[1] / scale))
        h = max(1, int(shape[0] / scale))
        
        # Создаем случайный шум и растягиваем его (сглаживая) до нужного размера
        small_noise = np.random.rand(h, w)
        img = Image.fromarray((small_noise * 255).astype(np.uint8), 'L')
        img = img.resize((shape[1], shape[0]), Image.Resampling.BICUBIC)
        
        noise += (np.array(img) / 255.0) * amp
        max_amp += amp
        amp *= persistence
        scale = max(1, scale / 2.0)
        
    return noise / max_amp

def create_texture(filename, intensity_map, color1, color2, color3, img_size=512, sq_size=384):
    """Конвертация карты интенсивности в цветное изображение и сохранение квадратом"""
    # Интерполируем цвета по карте шума (от 0 до 1)
    r = np.interp(intensity_map,[0, 0.5, 1], [color1[0], color2[0], color3[0]])
    g = np.interp(intensity_map, [0, 0.5, 1], [color1[1], color2[1], color3[1]])
    b = np.interp(intensity_map, [0, 0.5, 1], [color1[2], color2[2], color3[2]])
    
    rgb = np.stack([r, g, b], axis=-1).astype(np.uint8)
    
    # Создаем АБСОЛЮТНО КВАДРАТНУЮ маску (альфа-канал 255)
    alpha = np.full((sq_size, sq_size), 255, dtype=np.uint8)
    rgba = np.concatenate([rgb, alpha[..., np.newaxis]], axis=-1)
    
    # Создаем пустое прозрачное полотно 
    img = Image.new("RGBA", (img_size, img_size), (0, 0, 0, 0))
    sq_img = Image.fromarray(rgba, "RGBA")
    
    # Вставляем наш квадрат ровно по центру
    offset = (img_size - sq_size) // 2
    img.paste(sq_img, (offset, offset))
    
    img.save(filename)
    print(f"[+] Сгенерирован {filename}")

def main():
    img_size = 512
    sq_size = 384
    
    print("Генерация фрактальных текстур. Жди, процесс идёт...")

    # Матрица дистанции от центра для эффекта "затенения к краям" (limb darkening)
    x = np.linspace(-1, 1, sq_size)
    y = np.linspace(-1, 1, sq_size)
    X, Y = np.meshgrid(x, y)
    dist = np.sqrt(X**2 + Y**2)

    # ==========================
    # 1. ГЕНЕРАЦИЯ СОЛНЦА
    # ==========================
    # Шум плазмы
    sun_noise = generate_fractal_noise((sq_size, sq_size), base_scale=64, octaves=6)
    
    # Центр ярче, края темнее (эффект шара для квадрата)
    sun_glow = np.clip(1.3 - dist * 0.8, 0, 1)
    sun_intensity = sun_noise * 0.3 + sun_glow * 0.7
    sun_intensity = np.clip(sun_intensity, 0, 1)
    
    # Цвета: Тёмно-красный -> Оранжевый -> Ярко-белый центр
    c1_sun = np.array([180, 20, 0])
    c2_sun = np.array([255, 140, 0])
    c3_sun = np.array([255, 255, 255])
    
    create_texture("sun.png", sun_intensity, c1_sun, c2_sun, c3_sun, img_size, sq_size)

    # ==========================
    # 2. ГЕНЕРАЦИЯ ЛУНЫ
    # ==========================
    # Генерируем два слоя шума: крупные моря и мелкие кратеры/рельеф
    moon_large = generate_fractal_noise((sq_size, sq_size), base_scale=128, octaves=3)
    moon_small = generate_fractal_noise((sq_size, sq_size), base_scale=16, octaves=5)
    
    moon_noise = moon_large * 0.6 + moon_small * 0.4
    
    # Небольшое затенение по краям, чтобы Луна тоже казалась немного объемной
    moon_shade = np.clip(1.1 - dist * 0.4, 0, 1)
    moon_intensity = moon_noise * 0.8 * moon_shade
    moon_intensity = np.clip(moon_intensity, 0, 1)
    
    # Цвета: Тёмные кратеры -> Серый грунт -> Светлые возвышенности
    c1_moon = np.array([40, 40, 45])
    c2_moon = np.array([120, 120, 125])
    c3_moon = np.array([210, 210, 220])
    
    create_texture("moon.png", moon_intensity, c1_moon, c2_moon, c3_moon, img_size, sq_size)

if __name__ == "__main__":
    main()