using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ConstructionTimePredictor.Models;
using ConstructionTimePredictor.Services;
using Microsoft.Win32;

namespace ConstructionTimePredictor
{
    public partial class MainWindow : Window
    {
        private readonly MLService _mlService = new();

        private static readonly string DataFolder =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
        private static readonly string DataPath =
            Path.Combine(DataFolder, "construction_projects.csv");
        private static readonly string ModelPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "construction_time_model.zip");

        public MainWindow()
        {
            InitializeComponent();
            CheckDataStatus();
            CheckSavedModel();
        }

        private void CheckDataStatus()
        {
            if (File.Exists(DataPath))
            {
                var lineCount = File.ReadAllLines(DataPath).Length - 1;
                DataStatusText.Text = $"Файл найден ({lineCount} записей)";
            }
            else
            {
                DataStatusText.Text = "Файл не найден. Нажмите «Сгенерировать данные»";
            }
        }

        private void CheckSavedModel()
        {
            if (File.Exists(ModelPath))
            {
                LoadedModelText.Text = $"Сохранённая модель найдена: {Path.GetFileName(ModelPath)}";
            }
        }

        // ---------- ВКЛАДКА 1: ОБУЧЕНИЕ ----------

        private void GenerateDataButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DataGenerator.GenerateDataset(DataPath, count: 1000);
                CheckDataStatus();
                MessageBox.Show(
                    $"Сгенерировано 1000 записей.\n\nФайл: {DataPath}",
                    "Данные созданы",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка генерации: {ex.Message}",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenDataButton_Click(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(DataPath))
            {
                MessageBox.Show("Файл данных ещё не создан.",
                    "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(DataPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось открыть файл: {ex.Message}",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void TrainButton_Click(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(DataPath))
            {
                MessageBox.Show("Сначала сгенерируйте данные.",
                    "Нет данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedItem = (ComboBoxItem)AlgorithmCombo.SelectedItem;
            var algorithm = selectedItem.Tag?.ToString() ?? "Sdca";

            TrainButton.IsEnabled = false;
            SaveModelButton.IsEnabled = false;
            TrainProgressBar.Visibility = Visibility.Visible;
            TrainProgressBar.IsIndeterminate = true;
            MetricsTextBox.Text = "Обучение в процессе... Пожалуйста, подождите.\n" +
                                  "(Кросс-валидация на 5 фолдах может занять некоторое время)";

            try
            {
                TrainingResult result = await Task.Run(() =>
                    _mlService.TrainModel(DataPath, algorithm));

                var sb = new StringBuilder();
                sb.AppendLine("╔══════════════════════════════════════════════════════════╗");
                sb.AppendLine("║        РЕЗУЛЬТАТЫ ОБУЧЕНИЯ МОДЕЛИ РЕГРЕССИИ              ║");
                sb.AppendLine("╚══════════════════════════════════════════════════════════╝");
                sb.AppendLine();
                sb.AppendLine($"Алгоритм:                     {result.Algorithm}");
                sb.AppendLine($"Дата/время:                   {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
                sb.AppendLine();
                sb.AppendLine("── Оценка на тестовой выборке (20% данных) ──");
                sb.AppendLine($"  R² (коэфф. детерминации):   {result.RSquared:F4}");
                sb.AppendLine($"  RMSE (среднеквадр. ошибка): {result.RMSE:F2} дней");
                sb.AppendLine($"  MAE (средн. абс. ошибка):   {result.MAE:F2} дней");
                sb.AppendLine($"  Loss Function:              {result.LossFunction:F4}");
                sb.AppendLine();
                sb.AppendLine("── Кросс-валидация (5 фолдов) ──");
                sb.AppendLine($"  Средний R²:                 {result.CrossValidationRSquared:F4}");
                sb.AppendLine($"  Средний RMSE:               {result.CrossValidationRMSE:F2} дней");
                sb.AppendLine();
                sb.AppendLine("── Интерпретация ──");
                sb.AppendLine(InterpretR2(result.RSquared));

                MetricsTextBox.Text = sb.ToString();

                SaveModelButton.IsEnabled = true;
                ModelStatusText.Text = "Модель обучена. Можно сохранить.";
            }
            catch (Exception ex)
            {
                MetricsTextBox.Text = $"Ошибка обучения:\n{ex.Message}\n\n{ex.StackTrace}";
                MessageBox.Show(ex.Message, "Ошибка обучения",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                TrainButton.IsEnabled = true;
                TrainProgressBar.IsIndeterminate = false;
                TrainProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        private static string InterpretR2(double r2)
        {
            return r2 switch
            {
                >= 0.9 => "  ✓ Отличное качество модели (R² ≥ 0.9).",
                >= 0.75 => "  ✓ Хорошее качество модели (R² ≥ 0.75).",
                >= 0.5 => "  ~ Удовлетворительное качество. Можно попробовать другой алгоритм.",
                _ => "  ✗ Низкое качество. Попробуйте другой алгоритм или больше данных."
            };
        }

        private void SaveModelButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _mlService.SaveModel(ModelPath);
                ModelStatusText.Text = $"Модель сохранена: {ModelPath}";
                LoadedModelText.Text = $"Сохранённая модель найдена: {Path.GetFileName(ModelPath)}";
                MessageBox.Show(
                    $"Модель успешно сохранена в файл:\n{ModelPath}",
                    "Сохранение",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения: {ex.Message}",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ---------- ВКЛАДКА 2: ПРОГНОЗИРОВАНИЕ ----------

        private void LoadModelButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "ML.NET модель (*.zip)|*.zip",
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                FileName = Path.GetFileName(ModelPath)
            };

            if (File.Exists(ModelPath))
            {
                dlg.FileName = ModelPath;
            }

            if (dlg.ShowDialog() != true) return;

            try
            {
                _mlService.LoadModel(dlg.FileName);
                LoadedModelText.Text = $"Загружена модель: {Path.GetFileName(dlg.FileName)}";
                PredictButton.IsEnabled = true;
                PredictionResultText.Text = "Модель готова. Введите параметры и нажмите «Выполнить прогноз».";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки модели: {ex.Message}",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PredictButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_mlService.IsModelReady)
            {
                MessageBox.Show("Сначала загрузите модель.",
                    "Нет модели", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                if (!float.TryParse(PlannedDurationBox.Text,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out float planned))
                {
                    // Попробуем и русскую локаль
                    if (!float.TryParse(PlannedDurationBox.Text, out planned))
                        throw new FormatException("Запланированная длительность должна быть числом.");
                }

                if (!float.TryParse(WorkersCountBox.Text,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out float workers))
                {
                    if (!float.TryParse(WorkersCountBox.Text, out workers))
                        throw new FormatException("Количество рабочих должно быть числом.");
                }

                if (planned <= 0) throw new FormatException("Длительность должна быть больше 0.");
                if (workers <= 0) throw new FormatException("Количество рабочих должно быть больше 0.");

                var projectType = ((ComboBoxItem)ProjectTypeCombo.SelectedItem).Tag?.ToString() ?? "Residential";
                var weather     = ((ComboBoxItem)WeatherCombo.SelectedItem).Tag?.ToString() ?? "Sunny";
                var projectTypeRu = ((ComboBoxItem)ProjectTypeCombo.SelectedItem).Content?.ToString() ?? "";
                var weatherRu     = ((ComboBoxItem)WeatherCombo.SelectedItem).Content?.ToString() ?? "";

                var input = new ProjectData
                {
                    PlannedDuration = planned,
                    ProjectType = projectType,
                    WorkersCount = workers,
                    WeatherConditions = weather
                };

                float prediction = _mlService.Predict(input);
                float deviation = prediction - planned;
                float deviationPercent = (deviation / planned) * 100;

                PredictionResultText.Text =
                    $"Прогнозная длительность: {prediction:F1} дней";

                var sb = new StringBuilder();
                sb.AppendLine($"Параметры проекта:");
                sb.AppendLine($"  • Запланированная длительность: {planned:F0} дн.");
                sb.AppendLine($"  • Тип объекта:                  {projectTypeRu}");
                sb.AppendLine($"  • Количество рабочих:           {workers:F0}");
                sb.AppendLine($"  • Погодные условия:             {weatherRu}");
                sb.AppendLine();
                sb.AppendLine($"Отклонение от плана: {deviation:+0.0;-0.0;0.0} дн. ({deviationPercent:+0.0;-0.0;0.0}%)");
                sb.AppendLine();
                if (deviation > 0)
                    sb.AppendLine($"⚠ Прогнозируется задержка. Рекомендуется заложить резерв.");
                else if (deviation < -5)
                    sb.AppendLine($"✓ Прогнозируется опережение графика.");
                else
                    sb.AppendLine($"✓ Прогноз близок к плану.");

                PredictionDetailsText.Text = sb.ToString();
            }
            catch (FormatException fex)
            {
                MessageBox.Show(fex.Message, "Неверный ввод",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка прогноза: {ex.Message}",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
