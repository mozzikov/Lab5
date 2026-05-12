using Microsoft.ML.Data;

namespace ConstructionTimePredictor.Models
{
    /// <summary>
    /// Входные данные для модели - характеристики строительного проекта.
    /// </summary>
    public class ProjectData
    {
        [LoadColumn(0)]
        public float PlannedDuration { get; set; } // Запланированная длительность (дней)

        [LoadColumn(1)]
        public string ProjectType { get; set; } = string.Empty; // Тип объекта

        [LoadColumn(2)]
        public float WorkersCount { get; set; } // Количество рабочих

        [LoadColumn(3)]
        public string WeatherConditions { get; set; } = string.Empty; // Погодные условия

        [LoadColumn(4)]
        [ColumnName("Label")]
        public float ActualDuration { get; set; } // Фактическая длительность (цель)
    }

    /// <summary>
    /// Результат прогноза модели.
    /// </summary>
    public class ProjectPrediction
    {
        [ColumnName("Score")]
        public float PredictedDuration { get; set; }
    }
}
