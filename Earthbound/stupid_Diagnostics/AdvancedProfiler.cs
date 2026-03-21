using System;
using System.IO;
using System.Diagnostics;
using OpenTK.Mathematics;

namespace EarthBound.Diagnostics
{
    public static class AdvancedProfiler
    {
        public static bool IsRecording = false;
        private static StreamWriter writer;
        private static Stopwatch fiveSecondTimer = new Stopwatch();

        // Статистика
        public static long FacesEvaluated = 0;
        public static long FacesDrawn = 0;
        public static int ChunksMeshed = 0;
        public static long MeshGenTimeMs = 0;

        // НОВЫЕ ТАЙМЕРЫ (Точечный профиль)
        public static double TerrainGenTimeMs = 0;
        public static double LightCalcTimeMs = 0;
        public static double UploadTimeMs = 0;
        public static double CullingTimeMs = 0;
        public static int UploadsCount = 0;

        public static void Toggle()
        {
            IsRecording = !IsRecording;
            if (IsRecording)
            {
                writer = new StreamWriter("advanced_log.txt", false) { AutoFlush = true };
                writer.WriteLine("=== ADVANCED PROFILING STARTED ===");
                fiveSecondTimer.Restart();
                ResetStats();
            }
            else
            {
                if (writer != null)
                {
                    writer.WriteLine("=== ADVANCED PROFILING STOPPED ===");
                    writer.Close();
                    writer = null;
                }
                fiveSecondTimer.Stop();
            }
        }

        public static void ResetStats()
        {
            FacesEvaluated = 0; FacesDrawn = 0; ChunksMeshed = 0; MeshGenTimeMs = 0;
            TerrainGenTimeMs = 0; LightCalcTimeMs = 0; UploadTimeMs = 0; CullingTimeMs = 0; UploadsCount = 0;
        }

        public static void Update(int fps, int tps, Vector3 pos)
        {
            if (!IsRecording) return;

            if (fiveSecondTimer.Elapsed.TotalSeconds >= 5.0)
            {
                writer.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] FPS: {fps} | TPS: {tps} | XYZ: {pos.X:0.0} / {pos.Y:0.0} / {pos.Z:0.0}");
                writer.WriteLine($"   [MAIN THREAD / GPU] GL Uploads: {UploadsCount} | Upload Time: {UploadTimeMs:0.00}ms | Frustum Culling: {CullingTimeMs:0.00}ms");
                writer.WriteLine($"   [BACKGROUND / CPU] Chunks Meshed: {ChunksMeshed} | Mesh Time: {MeshGenTimeMs}ms");
                writer.WriteLine($"   [BACKGROUND / CPU] Terrain Gen: {TerrainGenTimeMs:0.00}ms | Lighting: {LightCalcTimeMs:0.00}ms");
                writer.WriteLine($"   [GEOMETRY] Faces Evaluated: {FacesEvaluated} | Faces Kept: {FacesDrawn}");
                writer.WriteLine("---------------------------------------------------");

                ResetStats();
                fiveSecondTimer.Restart();
            }
        }

        public static void LogChunkStart(Vector2i coord) { }

        public static void LogChunkEnd(Vector2i coord, long timeMs)
        {
            if (!IsRecording) return;
            ChunksMeshed++;
            MeshGenTimeMs += timeMs;
        }
    }
}