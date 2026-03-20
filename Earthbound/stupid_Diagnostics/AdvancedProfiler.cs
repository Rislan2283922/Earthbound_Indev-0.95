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

        // Низкоуровневая статистика
        public static long FacesEvaluated = 0;
        public static long FacesDrawn = 0;
        public static int ChunksMeshed = 0;
        public static long MeshGenTimeMs = 0;

        public static void Toggle()
        {
            IsRecording = !IsRecording;
            if (IsRecording)
            {
                writer = new StreamWriter("advanced_log.txt", false);
                writer.AutoFlush = true;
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
            FacesEvaluated = 0;
            FacesDrawn = 0;
            ChunksMeshed = 0;
            MeshGenTimeMs = 0;
        }

        public static void Update(int fps, int tps, Vector3 pos)
        {
            if (!IsRecording) return;

            if (fiveSecondTimer.Elapsed.TotalSeconds >= 5.0)
            {
                writer.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] FPS: {fps} | TPS: {tps} | XYZ: {pos.X:0.0} / {pos.Y:0.0} / {pos.Z:0.0}");
                writer.WriteLine($"   [MEMORY/MESH] Chunks Remeshed: {ChunksMeshed} | Total Mesh Time: {MeshGenTimeMs}ms");
                writer.WriteLine($"   [GEOMETRY] Faces Evaluated (Culling checks): {FacesEvaluated} | Faces Kept (Added to buffers): {FacesDrawn}");
                writer.WriteLine("---------------------------------------------------");

                ResetStats();
                fiveSecondTimer.Restart();
            }
        }

        public static void LogChunkStart(Vector2i coord)
        {
            if (!IsRecording) return;
            writer.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Started building mesh for chunk {coord.X}, {coord.Y}");
        }

        public static void LogChunkEnd(Vector2i coord, long timeMs)
        {
            if (!IsRecording) return;
            writer.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Finished chunk {coord.X}, {coord.Y} in {timeMs}ms");
            ChunksMeshed++;
            MeshGenTimeMs += timeMs;
        }
    }
}