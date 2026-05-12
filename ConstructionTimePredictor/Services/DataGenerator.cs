using System;
using System.IO;
using System.Text;

namespace ConstructionTimePredictor.Services
{
    /// <summary>
    /// Генератор синтетического набора данных по строительным проектам.
    /// Формула отражает реалистичные зависимости:
    /// - Промышленные объекты строятся дольше жилых
    /// - Плохая погода увеличивает длительность
    /// - Большее число рабочих уменьшает длительность (с нелинейной отдачей)
    /// </summary>
    public static class DataGenerator
    {
        private static readonly string[] ProjectTypes = { "Residential", "Commercial", "Industrial" };
        private static readonly string[] WeatherTypes = { "Sunny", "Cloudy", "Rainy", "Snowy" };

        public static void GenerateDataset(string filePath, int count = 1000)
        {
            var random = new Random(42); // фиксированный seed для воспроизводимости

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var sb = new StringBuilder();
            sb.AppendLine("PlannedDuration,ProjectType,WorkersCount,WeatherConditions,ActualDuration");

            for (int i = 0; i < count; i++)
            {
                float plannedDuration = random.Next(30, 365);
                string projectType = ProjectTypes[random.Next(ProjectTypes.Length)];
                float workersCount = random.Next(10, 200);
                string weather = WeatherTypes[random.Next(WeatherTypes.Length)];

                float typeMultiplier = projectType switch
                {
                    "Residential" => 1.0f,
                    "Commercial" => 1.2f,
                    "Industrial" => 1.4f,
                    _ => 1.0f
                };

                float weatherMultiplier = weather switch
                {
                    "Sunny" => 1.0f,
                    "Cloudy" => 1.1f,
                    "Rainy" => 1.25f,
                    "Snowy" => 1.4f,
                    _ => 1.0f
                };

                // Коэффициент рабочих с убывающей отдачей (через sqrt)
                float workersFactor = MathF.Sqrt(100.0f / workersCount);

                // Случайный шум (включая возможные задержки)
                float noise = (float)(random.NextDouble() * 30 - 10); // от -10 до +20 дней

                float actualDuration = plannedDuration * typeMultiplier * weatherMultiplier * workersFactor + noise;

                if (actualDuration < 1) actualDuration = plannedDuration;

                sb.AppendLine($"{plannedDuration.ToString(System.Globalization.CultureInfo.InvariantCulture)}," +
                              $"{projectType}," +
                              $"{workersCount.ToString(System.Globalization.CultureInfo.InvariantCulture)}," +
                              $"{weather}," +
                              $"{actualDuration.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}");
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }
    }
}
