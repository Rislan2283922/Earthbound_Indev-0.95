import os
import subprocess
import shutil

# Путь к папке assets (скрипт должен лежать рядом с папкой assets или внутри проекта)
ROOT_DIR = os.path.join(os.getcwd(), "assets") 

# Если скрипт лежит прямо в assets, раскомментируй строку ниже:
# ROOT_DIR = os.getcwd()

print(f"Scanning directory: {ROOT_DIR}")

def force_convert_to_vorbis(file_path):
    # Имя временного файла
    temp_path = file_path + ".temp.ogg"
    
    # Итоговое имя (всегда .ogg)
    final_path = os.path.splitext(file_path)[0] + ".ogg"

    # Команда FFmpeg:
    # -i ...        : входной файл
    # -c:a libvorbis: ПРИНУДИТЕЛЬНО использовать кодек Vorbis (это исправит ошибку FLAC)
    # -q:a 4        : качество (4 ~ 128kbps, норм для игр)
    # -vn           : убрать видео (на всякий случай)
    # -y            : перезаписать без вопросов
    cmd = [
        "ffmpeg",
        "-y",
        "-i", file_path,
        "-c:a", "libvorbis", 
        "-q:a", "4",
        "-vn",
        temp_path
    ]

    try:
        # Запускаем конвертацию
        result = subprocess.run(
            cmd,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL
        )

        if result.returncode == 0 and os.path.exists(temp_path):
            # Если исходный файл был не .ogg (например .wav), удаляем его
            if file_path != final_path:
                os.remove(file_path)
            
            # Если исходный файл был .ogg (битый), move перезапишет его
            shutil.move(temp_path, final_path)
            
            print(f"[FIXED] {os.path.basename(file_path)} -> OGG Vorbis")
        else:
            print(f"[ERROR] Could not convert: {file_path}")
            if os.path.exists(temp_path):
                os.remove(temp_path)

    except Exception as e:
        print(f"[EXCEPTION] {e}")

# Рекурсивный обход
count = 0
for root, _, files in os.walk(ROOT_DIR):
    for file in files:
        # Проверяем расширения. В том числе и .ogg, чтобы ПЕРЕКОДИРОВАТЬ битые файлы
        if file.lower().endswith((".wav", ".mp3", ".flac", ".ogg")):
            full_path = os.path.join(root, file)
            
            # Пропускаем сам скрипт, если он случайно попал в выборку
            if file == "fix_audio.py":
                continue

            # Запускаем лечение
            force_convert_to_vorbis(full_path)
            count += 1

print(f"DONE. Processed {count} files.")НЕЕЕЕЕЕЕЕЕЕЕЕЕЕТ БЛЯТЬ НЕ ТРОЖ СУЧОНОК