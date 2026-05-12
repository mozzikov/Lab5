using System;
using System.IO;
using ConstructionTimePredictor.Models;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace ConstructionTimePredictor.Services
{
    /// <summary>
    /// Сервис машинного обучения: обучение, сохранение, загрузка модели и прогнозирование.
    /// </summary>
    public class MLService
    {
        private readonly MLContext _mlContext;
        private ITransformer? _model;
        private DataViewSchema? _schema;
        private PredictionEngine<ProjectData, ProjectPrediction>? _predictionEngine;

        public MLService()
        {
            _mlContext = new MLContext(seed: 0);
        }

        /// <summary>
        /// Обучение модели регрессии.
        /// </summary>
        /// <param name="dataPath">Путь к CSV-файлу с данными</param>
        /// <param name="algorithm">Алгоритм: Sdca, FastTree, LbfgsPoisson</param>
        public TrainingResult TrainModel(string dataPath, string algorithm = "Sdca")
        {
            // 1. Загрузка данных
            IDataView data = _mlContext.Data.LoadFromTextFile<ProjectData>(
                dataPath,
                hasHeader: true,
                separatorChar: ',');

            // 2. Разделение на обучающую и тестовую выборки (80/20)
            DataOperationsCatalog.TrainTestData split =
                _mlContext.Data.TrainTestSplit(data, testFraction: 0.2, seed: 0);

            // 3. Построение конвейера предобработки:
            //    - One-Hot Encoding для категориальных признаков (тип объекта, погода)
            //    - Объединение всех признаков в один вектор
            //    - Нормализация признаков (MinMax)
            var preprocessingPipeline = _mlContext.Transforms.Categorical
                    .OneHotEncoding("ProjectTypeEncoded", nameof(ProjectData.ProjectType))
                .Append(_mlContext.Transforms.Categorical
                    .OneHotEncoding("WeatherEncoded", nameof(ProjectData.WeatherConditions)))
                .Append(_mlContext.Transforms.Concatenate("Features",
                    nameof(ProjectData.PlannedDuration),
                    nameof(ProjectData.WorkersCount),
                    "ProjectTypeEncoded",
                    "WeatherEncoded"))
                .Append(_mlContext.Transforms.NormalizeMinMax("Features"));

            // 4. Выбор алгоритма обучения
            IEstimator<ITransformer> trainer = algorithm switch
            {
                "FastTree" => _mlContext.Regression.Trainers.FastTree(
                    labelColumnName: "Label",
                    featureColumnName: "Features",
                    numberOfLeaves: 20,
                    numberOfTrees: 100,
                    minimumExampleCountPerLeaf: 10),

                "LbfgsPoisson" => _mlContext.Regression.Trainers.LbfgsPoissonRegression(
                    labelColumnName: "Label",
                    featureColumnName: "Features"),

                _ => _mlContext.Regression.Trainers.Sdca(
                    labelColumnName: "Label",
                    featureColumnName: "Features",
                    maximumNumberOfIterations: 100)
            };

            var trainingPipeline = preprocessingPipeline.Append(trainer);

            // 5. Обучение модели
            _model = trainingPipeline.Fit(split.TrainSet);
            _schema = data.Schema;

            // 6. Оценка качества на тестовой выборке
            IDataView predictions = _model.Transform(split.TestSet);
            RegressionMetrics metrics = _mlContext.Regression.Evaluate(
                predictions, labelColumnName: "Label");

            // Кросс-валидация для более надёжной оценки (5 фолдов)
            var cvResults = _mlContext.Regression.CrossValidate(
                data,
                trainingPipeline,
                numberOfFolds: 5,
                labelColumnName: "Label");

            double avgCvR2 = 0;
            double avgCvRmse = 0;
            foreach (var r in cvResults)
            {
                avgCvR2 += r.Metrics.RSquared;
                avgCvRmse += r.Metrics.RootMeanSquaredError;
            }
            avgCvR2 /= cvResults.Count;
            avgCvRmse /= cvResults.Count;

            // Создаём PredictionEngine
            _predictionEngine = _mlContext.Model
                .CreatePredictionEngine<ProjectData, ProjectPrediction>(_model);

            return new TrainingResult
            {
                Algorithm = algorithm,
                RSquared = metrics.RSquared,
                RMSE = metrics.RootMeanSquaredError,
                MAE = metrics.MeanAbsoluteError,
                LossFunction = metrics.LossFunction,
                CrossValidationRSquared = avgCvR2,
                CrossValidationRMSE = avgCvRmse
            };
        }

        public void SaveModel(string modelPath)
        {
            if (_model == null || _schema == null)
                throw new InvalidOperationException("Модель не обучена. Сначала выполните обучение.");

            var directory = Path.GetDirectoryName(modelPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            _mlContext.Model.Save(_model, _schema, modelPath);
        }

        public void LoadModel(string modelPath)
        {
            if (!File.Exists(modelPath))
                throw new FileNotFoundException($"Файл модели не найден: {modelPath}");

            _model = _mlContext.Model.Load(modelPath, out var schema);
            _schema = schema;
            _predictionEngine = _mlContext.Model
                .CreatePredictionEngine<ProjectData, ProjectPrediction>(_model);
        }

        public float Predict(ProjectData input)
        {
            if (_predictionEngine == null)
                throw new InvalidOperationException("Модель не загружена.");

            var prediction = _predictionEngine.Predict(input);
            return prediction.PredictedDuration;
        }

        public bool IsModelReady => _predictionEngine != null;
    }

    public class TrainingResult
    {
        public string Algorithm { get; set; } = string.Empty;
        public double RSquared { get; set; }
        public double RMSE { get; set; }
        public double MAE { get; set; }
        public double LossFunction { get; set; }
        public double CrossValidationRSquared { get; set; }
        public double CrossValidationRMSE { get; set; }
    }
}
