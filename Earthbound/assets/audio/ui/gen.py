import numpy as np
import soundfile as sf

SAMPLE_RATE = 44100

def generate_tone(freq_start, freq_end=None, duration=0.1, volume=0.5, wave_type='sine'):
    """
    Продвинутый генератор звука.
    - freq_start: начальная частота
    - freq_end: конечная частота (если нужно, чтобы звук 'съезжал')
    - wave_type: 'sine' (чистый колокольчик), 'square' (ретро-зуммер/ошибка)
    """
    if freq_end is None:
        freq_end = freq_start
        
    t = np.linspace(0, duration, int(SAMPLE_RATE * duration), False)
    
    # Математика для плавного изменения высоты тона (Chirp effect)
    phase = freq_start * t + 0.5 * (freq_end - freq_start) * (t**2 / duration)
    
    # Выбор типа волны
    if wave_type == 'sine':
        wave = np.sin(2 * np.pi * phase)
    elif wave_type == 'square':
        # Квадратная волна дает резкий, жужжащий 8-битный звук (идеально для ошибок)
        wave = np.sign(np.sin(2 * np.pi * phase))
        volume *= 0.5 # Квадратная волна громче, делаем тише
    
    # Огибающая (Envelope) - чтобы звук не щелкал в начале и плавно затухал
    attack_time = 0.01
    attack_samples = int(attack_time * SAMPLE_RATE)
    envelope = np.ones_like(t)
    
    if len(t) > attack_samples:
        # Плавное нарастание (10 мс)
        envelope[:attack_samples] = np.linspace(0, 1, attack_samples)
        # Плавное затухание до конца
        envelope[attack_samples:] = np.exp(-5 * (t[attack_samples:] - attack_time) / (duration - attack_time))
        
    return wave * envelope * volume

def silence(duration):
    return np.zeros(int(SAMPLE_RATE * duration))

def save_sound(filename, sequence):
    audio_data = np.concatenate(sequence)
    sf.write(filename, audio_data, SAMPLE_RATE)
    print(f"✅ Создан: {filename}")

# ==========================================
# 1. FAIL: Ретро-ошибка (Зуммер + съезжающий звук)
# ==========================================
# Используем 'square' волну для жесткости. 
# Смешиваем 150 и 155 Гц для создания неприятного "биения" (диссонанс).
# Последняя нота съезжает с 350 Гц вниз до 150 Гц.
fail_note_1 = generate_tone(150, duration=0.15, wave_type='square', volume=0.4) + \
              generate_tone(155, duration=0.15, wave_type='square', volume=0.4)

fail_note_last = generate_tone(350, freq_end=150, duration=0.4, wave_type='square', volume=0.6)

fail_seq =[
    fail_note_1, silence(0.05),
    fail_note_1, silence(0.05),
    fail_note_last
]

# ==========================================
# 2. TRUE: Радостный "бдзинь" (Успех)
# ==========================================
# Чистые синусоиды, быстрый подъем по мажорному аккорду.
true_seq =[
    generate_tone(400, duration=0.1, wave_type='sine', volume=0.5), silence(0.02),
    generate_tone(600, duration=0.1, wave_type='sine', volume=0.5), silence(0.02),
    generate_tone(800, duration=0.4, wave_type='sine', volume=0.5)
]

# ==========================================
# 3. WARNING: Внимание (Вибрато)
# ==========================================
# Чтобы звук отличался, он будет слегка дрожать по частоте.
# Имитируем вибрато быстрой сменой частот.
warning_note_1 = generate_tone(450, freq_end=430, duration=0.15, wave_type='sine', volume=0.6)
warning_note_last = generate_tone(700, freq_end=680, duration=0.35, wave_type='sine', volume=0.6)

warning_seq =[
    warning_note_1, silence(0.05),
    warning_note_1, silence(0.05),
    warning_note_last
]

# ==========================================
# 4. MESSAGE: Уникальный "Бульк" (Bloop) + Эхо
# ==========================================
# Очень быстро повышаем частоту с 300 до 1000 Гц за 0.08 секунд.
# Это создает звук капли/пузыря.
bloop = generate_tone(300, freq_end=1000, duration=0.08, wave_type='sine', volume=0.6)
bloop_echo1 = generate_tone(300, freq_end=1000, duration=0.08, wave_type='sine', volume=0.2)
bloop_echo2 = generate_tone(300, freq_end=1000, duration=0.08, wave_type='sine', volume=0.05)

message_seq =[
    bloop, silence(0.12),
    bloop_echo1, silence(0.12),
    bloop_echo2
]

# ==========================================
# ЗАПУСК
# ==========================================
if __name__ == "__main__":
    print("Генерируем уникальные UI звуки...")
    save_sound("notofication_fail.ogg", fail_seq)
    save_sound("notofication_true.ogg", true_seq)
    save_sound("notofication_warning.ogg", warning_seq)
    save_sound("notofication_messange.ogg", message_seq)
    print("Готово! Теперь звуки с характером.")