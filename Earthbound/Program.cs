using System;
using System.IO;
using System.Text;

namespace EarthBound
{
    public class DualWriter : TextWriter
    {
        private TextWriter originalOut;
        private StreamWriter fileOut;

        public DualWriter(string filePath)
        {
            originalOut = Console.Out;
            fileOut = new StreamWriter(filePath, false, Encoding.UTF8) { AutoFlush = true };
        }

        public override Encoding Encoding => originalOut.Encoding;

        public override void Write(char value)
        {
            originalOut.Write(value);
            fileOut.Write(value);
        }

        public override void Write(string value)
        {
            originalOut.Write(value);
            fileOut.Write(value);
        }

        public override void WriteLine(string? value)
        {
            string log = $"[{DateTime.Now:HH:mm:ss.fff}] {value}";
            originalOut.WriteLine(log);
            fileOut.WriteLine(log);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) fileOut.Dispose();
            base.Dispose(disposing);
        }
    }

    public class Program
    {
        static DualWriter dualWriter;

        static void Main(string[] args)
        {
            // Перехватываем вывод в лог-файл
            dualWriter = new DualWriter("performance_log.txt");
            Console.SetOut(dualWriter);
            Console.WriteLine("=== GAME STARTED ===");

            using (Game game = new Game(1280, 720))
            {
                game.Run();
            }

            Console.WriteLine("=== GAME EXITED ===");
            dualWriter.Dispose();
        }
    }
}