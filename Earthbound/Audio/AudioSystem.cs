using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;
using NVorbis;
using EarthBound.World;
namespace EarthBound.Audio

{
    public class AudioSystem : IDisposable
    {
        private ALDevice device;
        private ALContext context;
        private int waterSource;
        private int waterBuffer;
        private bool isWaterPlaying = false;

        private int waterStreamSource;
        private int waterStreamBuffer;
        // Cache for loaded sound buffers (FilePath -> BufferID)
        private Dictionary<string, int> bufferCache = new Dictionary<string, int>();

        // List of sound sources
        private const int MAX_SOURCES = 32;
        private List<int> sources = new List<int>();
        // --- MUSIC VARS ---
        private int musicSource;
        private int musicBuffer;
        private bool isMusicPlaying = false;
        private float timeSinceLastMusic = 0.0f;
        private float currentMusicGain = 0.0f;
        private const float MUSIC_FADE_SPEED = 0.3f; // Скорость затухания/нарастания
        // WEATHER VARS
        private int rainSource = -1;
        private int rainBuffer = 0;

        private int lavaSource = -1;
        private int lavaBuffer = 0;
        // Material sound mappings
        private Dictionary<string, List<string>> footstepLibrary = new Dictionary<string, List<string>>();
        private string blockPlaceSound = "assets/audio/blocks/block_place.ogg";
        private Random audioRnd = new Random();

        public AudioSystem()
        {
            try
            {
                // Initialize OpenAL
                device = ALC.OpenDevice(null);
                context = ALC.CreateContext(device, (int[])null);
                ALC.MakeContextCurrent(context);

                // Check errors
                ALError error = AL.GetError();
                if (error != ALError.NoError)
                {
                    Console.WriteLine($"[AUDIO ERROR] Init failed: {error}");
                }

                // Generate Sources Pool
                for (int i = 0; i < MAX_SOURCES; i++)
                {
                    int src = AL.GenSource();
                    if (AL.GetError() == ALError.NoError)
                        sources.Add(src);
                }

                // Set Distance Model for 3D Audio
                AL.DistanceModel(ALDistanceModel.LinearDistanceClamped);

                Console.WriteLine("[AUDIO] System Initialized.");
                LoadLibrary();
                // --- WATER INIT ---

                waterSource = AL.GenSource();
                AL.Source(waterSource, ALSourceb.Looping, true);
                AL.Source(waterSource, ALSourceb.SourceRelative, false); // ВАЖНО: false делает звук 3D (привязанным к миру)
                AL.Source(waterSource, ALSourcef.ReferenceDistance, 1.0f); // Начинает затухать сразу (в 1 блоке)
                AL.Source(waterSource, ALSourcef.MaxDistance, 5.0f); // Дальше 5 блоков ручей уже не слышно вообще
                AL.Source(waterSource, ALSourcef.RolloffFactor, 2.0f); // Затухает резко!



                // Загружаем звук (Убедись, что файл существует и он .ogg!)
                waterBuffer = GetBuffer("audio/sfx/water/Nearby_With_Water-Stream01.ogg");
                waterStreamSource = AL.GenSource();
                AL.Source(waterStreamSource, ALSourceb.Looping, true);
                AL.Source(waterStreamSource, ALSourceb.SourceRelative, false);
                // Делаем так, чтобы ручей было слышно ТОЛЬКО вблизи (затухает от 1 до 6 блоков)
                AL.Source(waterStreamSource, ALSourcef.ReferenceDistance, 1.0f);
                AL.Source(waterStreamSource, ALSourcef.MaxDistance, 6.0f);
                AL.Source(waterStreamSource, ALSourcef.RolloffFactor, 2.0f);

                waterStreamBuffer = GetBuffer("assets/audio/sfx/water/01.ogg");

                // ------------------
                musicSource = AL.GenSource();
                AL.Source(musicSource, ALSourceb.Looping, false);
                musicBuffer = GetBuffer("assets/audio/music/loop.ogg");

            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AUDIO CRITICAL] {ex.Message}");
            }
        }
        public void StopRainImmediate()
        {
            if (rainSource != -1 && AL.GetSource(rainSource, ALGetSourcei.SourceState) == (int)ALSourceState.Playing)
            {
                AL.Source(rainSource, ALSourcef.Gain, 0f);
                AL.SourceStop(rainSource);
            }
        }
        public void PlayBucketSound(bool isFilling, Vector3 pos)
        {
            float pitch = isFilling ? 0.7f : 1.3f;
            PlaySound("assets/audio/sfx/water/01.ogg", pos, pitch, 1.0f, 5.0f, true);
        }

        public void PlayLavaSplash(Vector3 pos)
        {
            PlaySound("assets/audio/sfx/lava/lava_splash.ogg", pos, 1.0f, 1.0f, 8.0f); // 3D
        }

        public void PlaySteamSound(Vector3 pos)
        {
            int rnd = new Random().Next(1, 6);
            PlaySound($"assets/audio/sfx/steam/0{rnd}.ogg", pos, 1.0f + (float)(new Random().NextDouble() * 0.2f - 0.1f), 0.8f, 10.0f); // 3D
        }

        // Вставь этот метод для обновления звука лавы:
        public void UpdateLavaAmbience(float volumeTarget, Vector3 pos)
        {
            if (lavaBuffer == 0) return;
            if (lavaSource == -1)
            {
                lavaSource = AL.GenSource();
                AL.Source(lavaSource, ALSourceb.Looping, true);
                AL.Source(lavaSource, ALSourceb.SourceRelative, false);
                AL.Source(lavaSource, ALSourcef.ReferenceDistance, 1.0f);
                AL.Source(lavaSource, ALSourcef.MaxDistance, 4.0f);
                AL.Source(lavaSource, ALSourcef.RolloffFactor, 3.0f);
            }

            float finalVolume = volumeTarget * Settings.SoundVolume;
            AL.Source(lavaSource, ALSource3f.Position, pos.X, pos.Y, pos.Z);

            if (finalVolume > 0.01f)
            {
                if (AL.GetSource(lavaSource, ALGetSourcei.SourceState) != (int)ALSourceState.Playing)
                {
                    AL.Source(lavaSource, ALSourcei.Buffer, lavaBuffer);
                    AL.SourcePlay(lavaSource);
                }
                AL.Source(lavaSource, ALSourcef.Gain, finalVolume);
            }
            else AL.SourceStop(lavaSource);
        }
        public void UpdateWaterStream(float volumeTarget, Vector3 playerPos)
        {
            if (waterStreamBuffer == 0) return;
            float finalVolume = volumeTarget * Settings.SoundVolume;

            // ИСПРАВЛЕНИЕ 1: Обновляем позицию плавно каждый кадр
            AL.Source(waterStreamSource, ALSource3f.Position, playerPos.X, playerPos.Y, playerPos.Z);

            if (finalVolume > 0.01f)
            {
                if (AL.GetSource(waterStreamSource, ALGetSourcei.SourceState) != (int)ALSourceState.Playing)
                {
                    AL.Source(waterStreamSource, ALSourcei.Buffer, waterStreamBuffer);
                    AL.SourcePlay(waterStreamSource);
                }

                // ИСПРАВЛЕНИЕ 2: Плавная интерполяция громкости вместо скачков
                AL.GetSource(waterStreamSource, ALSourcef.Gain, out float currentVol);
                float smoothVol = MathHelper.Lerp(currentVol, finalVolume, 0.1f);
                AL.Source(waterStreamSource, ALSourcef.Gain, smoothVol);
            }
            else
            {
                // ИСПРАВЛЕНИЕ 3: Вместо резкого Stop, плавно уводим звук в ноль
                AL.GetSource(waterStreamSource, ALSourcef.Gain, out float currentVol);
                if (currentVol > 0.05f)
                {
                    AL.Source(waterStreamSource, ALSourcef.Gain, currentVol * 0.8f);
                }
                else
                {
                    AL.SourceStop(waterStreamSource);
                }
            }
        }

        private void LoadLibrary()
        {
            // 1. Загрузка шагов (сканирование папок)
            string root = Path.Combine("assets", "audio", "footsteps");
            if (Directory.Exists(root))
            {
                string[] folders = Directory.GetDirectories(root);
                foreach (var folder in folders)
                {
                    string category = new DirectoryInfo(folder).Name.ToLowerInvariant();
                    string[] files = Directory.GetFiles(folder, "*.ogg");
                    if (files.Length > 0)
                    {
                        footstepLibrary[category] = new List<string>(files);
                        foreach (var f in files) GetBuffer(f);
                    }
                }
            }

            // 2. Предзагрузка спец. звуков (ВЫНЕСЕНО ИЗ ЦИКЛА!)
            GetBuffer(blockPlaceSound);
            GetBuffer("assets/audio/sfx/garden/hoe.ogg"); // Hoe hit sound
            lavaBuffer = GetBuffer("assets/audio/sfx/lava/lava_ambient.ogg");
            rainBuffer = GetBuffer("assets/audio/environment/rain/01.ogg");
            GetBuffer("assets/audio/sfx/water/Nearby_With_Water-Stream01.ogg"); // ИСПРАВЛЕНА ОПЕЧАТКА (.wav -> .ogg)
            GetBuffer("assets/audio/music/minecraft_track (1).ogg"); // Music

            // 3. Предзагрузка UI звуков
            GetBuffer("assets/audio/ui/click.ogg");
            GetBuffer("assets/audio/ui/notofication_fail.ogg");
            GetBuffer("assets/audio/ui/notofication_messange.ogg");
            GetBuffer("assets/audio/ui/notofication_true.ogg");
            GetBuffer("assets/audio/ui/notofication_warning.ogg");
        }

        // Get or Load Buffer from OGG
        private int GetBuffer(string filepath)
        {
            if (bufferCache.ContainsKey(filepath)) return bufferCache[filepath];

            if (!File.Exists(filepath))
            {
                // Fallback for paths without "assets/" prefix if called incorrectly
                if (File.Exists("assets/" + filepath)) filepath = "assets/" + filepath;
                else return 0;
            }

            try
            {
                using (var vorbis = new VorbisReader(filepath))
                {
                    // ИСПРАВЛЕНИЕ: Читаем сэмплы через динамический буфер в цикле!
                    // Это обходит баг "TotalSamples = 0" для криво сохраненных OGG файлов.
                    List<float> allSamples = new List<float>();
                    float[] readBuf = new float[8192];
                    int readCount;
                    while ((readCount = vorbis.ReadSamples(readBuf, 0, readBuf.Length)) > 0)
                    {
                        for (int i = 0; i < readCount; i++)
                        {
                            allSamples.Add(readBuf[i]);
                        }
                    }

                    float[] samples = allSamples.ToArray();
                    Console.WriteLine($"[AUDIO DEBUG] {filepath} samples={samples.Length}");

                    // --- АВТО-КОНВЕРТАЦИЯ В МОНО ДЛЯ 3D-ЗВУКА ---
                    float[] monoSamples;
                    if (vorbis.Channels == 2)
                    {
                        // Количество фреймов = количество сэмплов / 2
                        int frames = samples.Length / 2;
                        monoSamples = new float[frames];

                        // Смешиваем Левый и Правый каналы
                        for (int i = 0; i < frames; i++)
                        {
                            monoSamples[i] = (samples[i * 2] + samples[i * 2 + 1]) / 2f;
                        }
                    }
                    else
                    {
                        // Если и так моно, просто берем как есть
                        monoSamples = samples;
                    }

                    // Конвертируем float в short (16-bit)
                    short[] shortSamples = new short[monoSamples.Length];
                    for (int i = 0; i < monoSamples.Length; i++)
                    {
                        int temp = (int)(32767f * monoSamples[i]);
                        if (temp > short_max) temp = short_max;
                        if (temp < short_min) temp = short_min;
                        shortSamples[i] = (short)temp;
                    }

                    int buffer = AL.GenBuffer();

                    // ВАЖНО: Всегда передаем в OpenAL как ALFormat.Mono16, 
                    // иначе 3D позиционирование убьет громкость стерео-файлов!
                    AL.BufferData(buffer, ALFormat.Mono16, shortSamples, vorbis.SampleRate);

                    bufferCache[filepath] = buffer;
                    return buffer;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"[AUDIO LOAD ERROR] {filepath}: {e.Message}");
                return 0;
            }
        }

        private const short short_max = short.MaxValue;
        private const short short_min = short.MinValue;

        // Find a free or unimportant source
        private int GetFreeSource()
        {
            foreach (int src in sources)
            {
                AL.GetSource(src, ALGetSourcei.SourceState, out int state);
                if ((ALSourceState)state != ALSourceState.Playing)
                    return src;
            }
            // If all busy, steal the first one (simple logic)
            return sources[0];
        }

        public void UpdateListener(Vector3 position, Vector3 lookAt, Vector3 up)
        {
            AL.Listener(ALListener3f.Position, position.X, position.Y, position.Z);

            float[] orientation = { lookAt.X, lookAt.Y, lookAt.Z, up.X, up.Y, up.Z };
            AL.Listener(ALListenerfv.Orientation, orientation);
        }

        // --- GAMEPLAY AUDIO METHODS ---

        // Play a random footstep for a material
        // изза огузка
        // Play a random footstep for a material
        public void PlayFootstep(string material, Vector3 pos, float volume = 1.0f, float speed = 1.0f)
        {
            Console.WriteLine($"FOOTSTEP MAT = '{material}'");

            // Проверяем, существует ли такая категория вообще
            if (!footstepLibrary.ContainsKey(material))
            {
                Console.WriteLine($"[AUDIO-DEBUG] ERROR: Sound category '{material}' NOT FOUND in library!");
                return;
            }

            var list = footstepLibrary[material];

            // Проверяем, не пустая ли папка
            if (list.Count == 0)
            {
                Console.WriteLine($"[AUDIO-DEBUG] ERROR: Category '{material}' is empty (no .ogg files)!");
                return;
            }

            string file = list[audioRnd.Next(list.Count)];
            Console.WriteLine($"[AUDIO-DEBUG] Playing file '{file}' for category '{material}'");

            // ВОЗВРАЩАЕМ 3D ЗВУК (Убрали true в конце). 
            // Передаем дистанцию 2.0f, чтобы создать мягкую сферу звука под ногами.
            PlaySound(file, pos, 0.9f + (float)(audioRnd.NextDouble() * 0.2f), volume, 2.0f);
        }

        public void PlayHitSound(string material, Vector3 pos)
        {
            if (!footstepLibrary.ContainsKey(material)) return;
            var list = footstepLibrary[material];
            string file = list[audioRnd.Next(list.Count)];

            // Питч выше (1.2), громкость ниже (0.4). Возвращаем 3D.
            PlaySound(file, pos, 1.2f, 0.4f, 2.0f);
        }

        public void PlayBreakSound(string material, Vector3 pos)
        {
            if (!footstepLibrary.ContainsKey(material)) return;

            var list = footstepLibrary[material];
            string file = list[audioRnd.Next(list.Count)];

            // Слой 1: Громкий, нормальный питч (Возвращаем 3D)
            PlaySound(file, pos, 0.8f, 1.0f, 2.0f);
            // Слой 2: Чуть ниже питч для "баса" разрушения
            PlaySound(file, pos, 0.6f, 0.7f, 2.0f);
            // Слой 3: Звук "чпок" (универсальный block place, но быстро), добавляет щелчок
            PlaySound(blockPlaceSound, pos, 1.5f, 0.5f, 2.0f);
        }

        public void PlayHoeSound(Vector3 pos, bool isFinished)
        {
            // Если закончили вспахивать - звук высокий (радостный), если в процессе - случайный низкий
            float pitch = isFinished ? 1.5f : 0.8f + (float)(new Random().NextDouble() * 0.3f);
            PlaySound("assets/audio/sfx/garden/hoe.ogg", pos, pitch, 1.0f, 2.0f); // 3D
        }


        // Universal place sound with pitch variations based on block "hardness/feel"
        public void PlayPlaceSound(BlockType type, Vector3 pos)
        {
            float pitch = 1.0f;
            switch (type)
            {
                case BlockType.STONE:
                case BlockType.COBBLESTONE: pitch = 0.9f; break;
                case BlockType.PLANKS:
                case BlockType.LOG: pitch = 0.8f; break;
                case BlockType.GLASS: pitch = 1.4f; break;
                case BlockType.GRASS: pitch = 1.1f; break;
                case BlockType.SAND: pitch = 1.2f; break;
            }

            // Random variation
            pitch += (float)(new Random().NextDouble() * 0.1f) - 0.05f;

            PlaySound(blockPlaceSound, pos, pitch, 0.8f, 2.0f); // 3D
        }


        // Core Play Method
        public void PlaySound(string file, Vector3 pos, float pitch, float gain, float refDist, bool isCentered = false)
        {
            int buffer = GetBuffer(file);
            if (buffer == 0) return;

            int source = GetFreeSource();

            float finalGain = gain * Settings.SoundVolume * Settings.MasterVolume;
            Console.WriteLine($"GAIN DEBUG: gain={gain} SettingsVolume={Settings.SoundVolume} final={finalGain}");
            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSourceb.Looping, false);
            AL.Source(source, ALSourcef.Pitch, pitch);
            AL.Source(source, ALSourcef.Gain, finalGain);

            if (isCentered)
            {
                // Звук от первого лица (играет прямо в ушах, не перепрыгивает)
                AL.Source(source, ALSourceb.SourceRelative, true);
                AL.Source(source, ALSource3f.Position, 0, 0, 0);
                AL.Source(source, ALSourcef.RolloffFactor, 0.0f); // Не затухает от дистанции
            }
            else
            {
                // Честный 3D звук
                AL.Source(source, ALSourceb.SourceRelative, false);
                AL.Source(source, ALSource3f.Position, pos.X, pos.Y, pos.Z);

                // ФИКС СКАЧКОВ В УШАХ: 
                // Задаем ReferenceDistance. Внутри этого радиуса (например 2.0f) звук считается "вплотную" 
                // и не пытается так агрессивно прыгать по левому/правому каналу при поворотах головы.
                AL.Source(source, ALSourcef.ReferenceDistance, refDist > 0 ? refDist : 1.0f);
                AL.Source(source, ALSourcef.MaxDistance, 40.0f);
                AL.Source(source, ALSourcef.RolloffFactor, 0.8f); // Чуть смягчили затухание
            }

            int err = (int)AL.GetError();
            AL.SourcePlay(source);
            Console.WriteLine($"AL error: {err}");
        }

        // ИСПРАВЛЕНИЕ: internal вместо public
        // --- UI AUDIO METHODS ---

        public void PlayUISound(string file, float pitch = 1.0f, float volume = 1.0f)
        {
            int buffer = GetBuffer(file);
            if (buffer == 0) return;

            int source = GetFreeSource();
            float finalGain = volume * Settings.SoundVolume * Settings.MasterVolume;

            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSourceb.Looping, false);

            // ВАЖНО: Делаем звук 2D, чтобы он играл прямо в уши, независимо от камеры
            AL.Source(source, ALSourceb.SourceRelative, true);
            AL.Source(source, ALSource3f.Position, 0, 0, 0);
            AL.Source(source, ALSourcef.Pitch, pitch);
            AL.Source(source, ALSourcef.Gain, finalGain);
            AL.Source(source, ALSourcef.RolloffFactor, 0.0f); // Нет затухания

            AL.SourcePlay(source);
        }

        public void PlayClick()
        {
            // Рандомизация звука клика (высота тона от 0.85 до 1.15)
            float pitch = 0.85f + (float)(new Random().NextDouble() * 0.3f);
            PlayUISound("assets/audio/ui/click.ogg", pitch, 0.8f);
        }
        internal void CheckOcclusion(int sourceId, WorldClass world, Vector3 listenerPos)
        {
            // Get Source Pos... Raycast to Listener... If hit solid -> Reduce Gain/Pitch
            // Requires Source tracking, skipping for optimization
        }

        public void PlayGameMusic(string file, float baseVolume)
        {
            int buffer = GetBuffer(file);
            if (buffer == 0) return;

            // Останавливаем старую музыку (например, из меню)
            AL.SourceStop(musicSource);

            // Настраиваем новый трек
            AL.Source(musicSource, ALSourcei.Buffer, buffer);
            AL.Source(musicSource, ALSourceb.Looping, false);

            // Сразу применяем громкость именно МУЗЫКИ из настроек
            currentMusicGain = baseVolume * Settings.MusicVolume * Settings.MasterVolume;
            AL.Source(musicSource, ALSourcef.Gain, currentMusicGain);

            AL.SourcePlay(musicSource);
            isMusicPlaying = true;
            timeSinceLastMusic = 0.0f;
        }

        public void UpdateMusic(float dt, bool isMenu, float volumeSetting)
        {
            if (musicBuffer == 0) return;

            AL.GetSource(musicSource, ALGetSourcei.SourceState, out int stateI);
            ALSourceState state = (ALSourceState)stateI;
            AL.GetSource(musicSource, ALSourceb.Looping, out bool isLooping);

            // Целевая громкость (к которой стремимся)
            float targetGain = 0.0f;

            if (isMenu)
            {
                // --- МЕНЮ ---
                AL.Source(musicSource, ALSourceb.Looping, true);

                // Если музыка не играет или мы пришли из игры (где не было лупа)
                if (state != ALSourceState.Playing || !isLooping)
                {
                    // Запускаем, если молчит
                    if (state != ALSourceState.Playing)
                    {
                        AL.Source(musicSource, ALSourcef.SecOffset, 0.0f);
                        AL.Source(musicSource, ALSourcei.Buffer, musicBuffer);
                        AL.SourcePlay(musicSource);
                        currentMusicGain = 0.0f; // Начинаем с тишины
                    }
                }
                targetGain = volumeSetting;
            }
            else
            {
                // --- ИГРА ---
                if (isLooping) // Если пришли из меню (музыка на репите)
                {
                    // Глушим музыку меню
                    targetGain = 0.0f;
                    if (currentMusicGain <= 0.01f)
                    {
                        AL.SourceStop(musicSource);
                        AL.Source(musicSource, ALSourceb.Looping, false);
                        isMusicPlaying = false;
                        timeSinceLastMusic = 0.0f;
                    }
                }
                else
                {
                    // Обычная логика эмбиента
                    if (state == ALSourceState.Playing)
                    {
                        isMusicPlaying = true;
                        targetGain = volumeSetting; // Плавно ведем к нужной громкости
                    }
                    else
                    {
                        // Музыка закончилась сама
                        if (isMusicPlaying)
                        {
                            isMusicPlaying = false;
                            timeSinceLastMusic = 0.0f;
                            currentMusicGain = 0.0f; // Сброс гейна для следующего раза
                        }

                        targetGain = 0.0f;
                        timeSinceLastMusic += dt;

                        // Пауза между треками (60 сек)
                        if (timeSinceLastMusic > 60.0f)
                        {
                            Random rnd = new Random();
                            if (rnd.Next(0, 1000) < 2)
                            {
                                float startPos = (float)rnd.NextDouble() * 120.0f;
                                AL.Source(musicSource, ALSourcei.Buffer, musicBuffer);
                                AL.Source(musicSource, ALSourcef.SecOffset, startPos);
                                AL.SourcePlay(musicSource);
                                currentMusicGain = 0.0f; // Старт с 0
                            }
                        }
                    }
                }
            }

            // --- ПЛАВНЫЙ ФЕЙДЕР ---
            if (currentMusicGain < targetGain)
            {
                currentMusicGain += dt * MUSIC_FADE_SPEED;
                if (currentMusicGain > targetGain) currentMusicGain = targetGain;
            }
            else if (currentMusicGain > targetGain)
            {
                currentMusicGain -= dt * MUSIC_FADE_SPEED;
                if (currentMusicGain < targetGain) currentMusicGain = targetGain;
            }

            AL.Source(musicSource, ALSourcef.Gain, currentMusicGain);
        }

        public void UpdateWaterAmbience(float volumeTarget)
        {
            if (waterBuffer == 0) return;

            // Умножаем на общую громкость из настроек
            float finalVolume = volumeTarget * Settings.SoundVolume;

            if (finalVolume > 0.01f)
            {
                // Если звук не играет, запускаем
                if (!isWaterPlaying)
                {
                    AL.Source(waterSource, ALSourcei.Buffer, waterBuffer);
                    AL.SourcePlay(waterSource);
                    isWaterPlaying = true;
                }
                // Обновляем громкость
                AL.Source(waterSource, ALSourcef.Gain, finalVolume);
            }
            else
            {
                // Если громкость 0, останавливаем
                if (isWaterPlaying)
                {
                    AL.SourceStop(waterSource);
                    isWaterPlaying = false;
                }
            }
        }
        public void PlayExplosion(Vector3 pos)
        {
            PlaySound("assets/audio/blocks/explosion.ogg", pos, 1.0f, 2.0f, 15.0f); // Сделал чуть громче (2.0f) и дальше слышно (15.0f)
        }

        public int PlayFuse(Vector3 pos)
        {
            int buffer = GetBuffer("assets/audio/blocks/fuse.ogg");
            if (buffer == 0) return 0;

            int source = GetFreeSource();
            float finalGain = 1.0f * Settings.SoundVolume;

            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSource3f.Position, pos.X, pos.Y, pos.Z);
            AL.Source(source, ALSourcef.Pitch, 1.0f);
            AL.Source(source, ALSourcef.Gain, finalGain);
            AL.Source(source, ALSourcef.ReferenceDistance, 2.0f);
            AL.Source(source, ALSourcef.MaxDistance, 15.0f);
            AL.Source(source, ALSourceb.Looping, true); // Зацикливаем шипение

            AL.SourcePlay(source);
            return source;
        }

        public void StopSound(int sourceId)
        {
            if (sourceId > 0) AL.SourceStop(sourceId);
        }

        public void Dispose()
        {
            AL.DeleteSource(waterStreamSource);
            // 1. Сначала удаляем обычные источники

            foreach (var s in sources) AL.DeleteSource(s);

            // 2. Удаляем источник воды (ВСТАВЛЯЕМ СЮДА)
            AL.SourceStop(waterSource); // На всякий случай останавливаем
            AL.DeleteSource(waterSource);

            // 3. Удаляем источник музыки
            AL.SourceStop(musicSource);
            AL.DeleteSource(musicSource);

            // 4. Удаляем буферы
            foreach (var b in bufferCache.Values) AL.DeleteBuffer(b);

            // 5. И только В КОНЦЕ уничтожаем контекст и устройство
            if (context != ALContext.Null)
            {
                ALC.MakeContextCurrent(ALContext.Null);
                ALC.DestroyContext(context);
            }
            if (device != ALDevice.Null)
            {
                ALC.CloseDevice(device);
            }
        }
        public void UpdateRainAmbience(float volumeTarget, Vector3 position)
        {
            if (rainBuffer == 0) return;
            if (rainSource == -1)
            {
                rainSource = AL.GenSource();
                AL.Source(rainSource, ALSourceb.Looping, true);
                // Делаем звук НЕ позиционным (ambient) — он одинаков со всех сторон
                // Это убирает эффект "бегающего звука" при движении
                AL.Source(rainSource, ALSourceb.SourceRelative, true);
                AL.Source(rainSource, ALSource3f.Position, 0f, 0f, 0f);
            }

            float finalVolume = volumeTarget * Settings.SoundVolume;

            if (finalVolume > 0.01f)
            {
                if (AL.GetSource(rainSource, ALGetSourcei.SourceState) != (int)ALSourceState.Playing)
                {
                    AL.Source(rainSource, ALSourcei.Buffer, rainBuffer);
                    AL.SourcePlay(rainSource);
                }
                AL.GetSource(rainSource, ALSourcef.Gain, out float currentVol);
                // Медленный lerp — плавное нарастание/убывание
                float lerpSpeed = currentVol < finalVolume ? 0.03f : 0.06f;
                AL.Source(rainSource, ALSourcef.Gain, MathHelper.Lerp(currentVol, finalVolume, lerpSpeed));
            }
            else
            {
                AL.GetSource(rainSource, ALSourcef.Gain, out float currentVol);
                if (currentVol > 0.01f)
                    AL.Source(rainSource, ALSourcef.Gain, currentVol * 0.92f);
                else
                    AL.SourceStop(rainSource);
            }
        }
    }
}