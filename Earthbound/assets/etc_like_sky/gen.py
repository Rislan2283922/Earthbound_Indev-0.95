import numpy as np
from PIL import Image

def generate_seamless_noise(size, exponent=1.6):
    """Генерирует 100% бесшовный фрактальный шум с помощью FFT"""
    noise = np.random.normal(size=(size, size))
    noise_fft = np.fft.fft2(noise)
    
    # Создаем частотный фильтр (чем выше частота, тем меньше амплитуда)
    fx = np.fft.fftfreq(size)
    fy = np.fft.fftfreq(size)
    FX, FY = np.meshgrid(fx, fy)
    freq = np.sqrt(FX**2 + FY**2)
    freq[0, 0] = 1.0 # Защита от деления на ноль
    
    # exponent определяет "пушистость". 1.8 - гладкие, 1.3 - зернистые
    filter_shape = 1.0 / (freq ** exponent)
    
    filtered_fft = noise_fft * filter_shape
    cloud_noise = np.real(np.fft.ifft2(filtered_fft))
    
    # Нормализация от 0.0 до 1.0
    return (cloud_noise - np.min(cloud_noise)) / (np.max(cloud_noise) - np.min(cloud_noise))

def create_realistic_clouds():
    size = 1024 # Идеальный размер для OpenGL
    print("Генерируем макро-формы облаков...")
    base_noise = generate_seamless_noise(size, exponent=1.8)
    
    print("Генерируем мелкие детали (внутренние точки/хлопья)...")
    detail_noise = generate_seamless_noise(size, exponent=1.2)
    
    # Смешиваем основы и детали
    noise = base_noise * 0.8 + detail_noise * 0.2
    noise = (noise - np.min(noise)) / (np.max(noise) - np.min(noise))

    # Пустой массив для картинки RGBA
    img = np.zeros((size, size, 4), dtype=np.uint8)

    # НАСТРОЙКИ ПЛОТНОСТИ:
    # Увеличь threshold (например до 0.55), если облаков слишком много
    threshold = 0.45 
    cloud_mask = noise > threshold

    # Считаем "толщину" облака от 0.0 (край) до 1.0 (самый центр)
    thickness = np.zeros_like(noise)
    thickness[cloud_mask] = (noise[cloud_mask] - threshold) / (1.0 - threshold)

    print("Раскрашиваем (белые края, серый низ, зернистость)...")
    
    # Цветовая палитра (вид снизу):
    # Тонкие края (thickness ~ 0) будут белыми (255)
    # Толстый центр (thickness ~ 1) будет темно-серым-синеватым
    R = 255 - (thickness * 135) # от 255 до 120
    G = 255 - (thickness * 130) # от 255 до 125
    B = 255 - (thickness * 110) # от 255 до 145 (чуть синеватый оттенок)

    # Добавляем "шум/точки" прямо в цвет, чтобы не было слишком пластиково
    grain = np.random.randint(-12, 12, size=(size, size))
    R = np.clip(R + grain, 0, 255)
    G = np.clip(G + grain, 0, 255)
    B = np.clip(B + grain, 0, 255)

    # Альфа канал: края плавно растворяются, центр плотный
    A = np.clip(thickness * 4.0, 0.0, 1.0) * 230 # Максимальная непрозрачность 230
    A[thickness > 0.3] = 250 # Плотный центр

    # Применяем маску
    img[:, :, 0] = R * cloud_mask
    img[:, :, 1] = G * cloud_mask
    img[:, :, 2] = B * cloud_mask
    img[:, :, 3] = A * cloud_mask

    # Сохраняем
    Image.fromarray(img).save("Clouds.png")
    print("Супер-бесшовные облака сохранены в Clouds.png!")

if __name__ == "__main__":
    create_realistic_clouds()