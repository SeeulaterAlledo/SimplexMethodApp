using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace SimplexMethodApp
{
    public partial class MainWindow : Window
    {
        private TextBox[] objectiveBoxes;
        private TextBox[,] constraintBoxes;
        private TextBox[] rhsBoxes;

        private double[] lastSolution;
        private double lastOptimalValue;
        private DataTable lastResultTable;

        public MainWindow()
        {
            InitializeComponent();
        }

        private void CreateTables_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(VariablesCountTextBox.Text, out int variables) || variables <= 0)
            {
                MessageBox.Show("Введите корректное количество переменных.");
                return;
            }

            if (!int.TryParse(ConstraintsCountTextBox.Text, out int constraints) || constraints <= 0)
            {
                MessageBox.Show("Введите корректное количество ограничений.");
                return;
            }

            CreateInputTables(variables, constraints);
        }

        private void CreateInputTables(int variables, int constraints)
        {
            ObjectivePanel.Children.Clear();
            ConstraintsGrid.Children.Clear();
            ConstraintsGrid.RowDefinitions.Clear();
            ConstraintsGrid.ColumnDefinitions.Clear();

            objectiveBoxes = new TextBox[variables];
            constraintBoxes = new TextBox[constraints, variables];
            rhsBoxes = new TextBox[constraints];

            for (int i = 0; i < variables; i++)
            {
                StackPanel row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(2)
                };

                row.Children.Add(new TextBlock
                {
                    Text = $"x{i + 1}:",
                    Width = 40,
                    VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeights.SemiBold
                });

                objectiveBoxes[i] = new TextBox
                {
                    Width = 80
                };

                row.Children.Add(objectiveBoxes[i]);
                ObjectivePanel.Children.Add(row);
            }

            for (int i = 0; i <= constraints; i++)
                ConstraintsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int j = 0; j <= variables + 1; j++)
                ConstraintsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            for (int j = 0; j < variables; j++)
            {
                TextBlock header = new TextBlock
                {
                    Text = $"x{j + 1}",
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(8),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetRow(header, 0);
                Grid.SetColumn(header, j);
                ConstraintsGrid.Children.Add(header);
            }

            TextBlock signHeader = new TextBlock
            {
                Text = "Знак",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(signHeader, 0);
            Grid.SetColumn(signHeader, variables);
            ConstraintsGrid.Children.Add(signHeader);

            TextBlock rhsHeader = new TextBlock
            {
                Text = "b",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(rhsHeader, 0);
            Grid.SetColumn(rhsHeader, variables + 1);
            ConstraintsGrid.Children.Add(rhsHeader);

            for (int i = 0; i < constraints; i++)
            {
                for (int j = 0; j < variables; j++)
                {
                    TextBox tb = new TextBox
                    {
                        Width = 70,
                        HorizontalContentAlignment = HorizontalAlignment.Center
                    };

                    constraintBoxes[i, j] = tb;
                    Grid.SetRow(tb, i + 1);
                    Grid.SetColumn(tb, j);
                    ConstraintsGrid.Children.Add(tb);
                }

                TextBlock sign = new TextBlock
                {
                    Text = "≤",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(12),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetRow(sign, i + 1);
                Grid.SetColumn(sign, variables);
                ConstraintsGrid.Children.Add(sign);

                rhsBoxes[i] = new TextBox
                {
                    Width = 70,
                    HorizontalContentAlignment = HorizontalAlignment.Center
                };
                Grid.SetRow(rhsBoxes[i], i + 1);
                Grid.SetColumn(rhsBoxes[i], variables + 1);
                ConstraintsGrid.Children.Add(rhsBoxes[i]);
            }

            ResultDataGrid.ItemsSource = null;
            AnswerTextBlock.Text = "Ответ: ";
            LogTextBox.Text = "Таблицы созданы.\n";
        }

        private void FillExample_Click(object sender, RoutedEventArgs e)
        {
            VariablesCountTextBox.Text = "2";
            ConstraintsCountTextBox.Text = "3";
            CreateInputTables(2, 3);

            objectiveBoxes[0].Text = "3";
            objectiveBoxes[1].Text = "5";

            constraintBoxes[0, 0].Text = "1";
            constraintBoxes[0, 1].Text = "0";
            rhsBoxes[0].Text = "4";

            constraintBoxes[1, 0].Text = "0";
            constraintBoxes[1, 1].Text = "2";
            rhsBoxes[1].Text = "12";

            constraintBoxes[2, 0].Text = "3";
            constraintBoxes[2, 1].Text = "2";
            rhsBoxes[2].Text = "18";

            LogTextBox.Text += "Тестовые данные заполнены.\n";
        }

        private void Solve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (objectiveBoxes == null || constraintBoxes == null || rhsBoxes == null)
                {
                    MessageBox.Show("Сначала создайте таблицы.");
                    return;
                }

                int variableCount = objectiveBoxes.Length;
                int constraintCount = rhsBoxes.Length;

                double[] c = new double[variableCount];
                double[,] a = new double[constraintCount, variableCount];
                double[] b = new double[constraintCount];

                for (int j = 0; j < variableCount; j++)
                {
                    if (!TryParseDouble(objectiveBoxes[j].Text, out c[j]))
                    {
                        MessageBox.Show($"Некорректный коэффициент целевой функции x{j + 1}.");
                        return;
                    }
                }

                for (int i = 0; i < constraintCount; i++)
                {
                    for (int j = 0; j < variableCount; j++)
                    {
                        if (!TryParseDouble(constraintBoxes[i, j].Text, out a[i, j]))
                        {
                            MessageBox.Show($"Некорректный коэффициент в ограничении {i + 1}, переменная x{j + 1}.");
                            return;
                        }
                    }

                    if (!TryParseDouble(rhsBoxes[i].Text, out b[i]))
                    {
                        MessageBox.Show($"Некорректное значение b в ограничении {i + 1}.");
                        return;
                    }

                    if (b[i] < 0)
                    {
                        MessageBox.Show("В этом учебном варианте все свободные члены b должны быть >= 0.");
                        return;
                    }
                }

                var result = SolveSimplex(a, b, c);

                lastSolution = result.Solution;
                lastOptimalValue = result.OptimalValue;
                lastResultTable = BuildResultTable(result.Solution, result.OptimalValue);

                ResultDataGrid.ItemsSource = lastResultTable.DefaultView;
                AnswerTextBlock.Text = $"Ответ: Fmax = {result.OptimalValue:0.###}";
                LogTextBox.Text = result.Log;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка решения: " + ex.Message);
            }
        }

        private bool TryParseDouble(string text, out double value)
        {
            text = text.Replace(',', '.');
            return double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private SimplexResult SolveSimplex(double[,] A, double[] b, double[] c)
        {
            int m = b.Length;
            int n = c.Length;

            int rows = m + 1;
            int cols = n + m + 1;

            double[,] table = new double[rows, cols];

            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                    table[i, j] = A[i, j];

                table[i, n + i] = 1;
                table[i, cols - 1] = b[i];
            }

            for (int j = 0; j < n; j++)
                table[m, j] = -c[j];

            int[] basis = new int[m];
            for (int i = 0; i < m; i++)
                basis[i] = n + i;

            StringBuilder log = new StringBuilder();
            log.AppendLine("Решение симплекс-методом:");
            log.AppendLine();

            int iteration = 1;

            while (true)
            {
                int pivotCol = -1;
                double minValue = 0;

                for (int j = 0; j < cols - 1; j++)
                {
                    if (table[m, j] < minValue)
                    {
                        minValue = table[m, j];
                        pivotCol = j;
                    }
                }

                if (pivotCol == -1)
                {
                    log.AppendLine("Все оценки неотрицательные. Оптимальное решение найдено.");
                    break;
                }

                log.AppendLine($"Итерация {iteration}");
                log.AppendLine($"Входящая переменная: x{pivotCol + 1}");

                int pivotRow = -1;
                double minRatio = double.MaxValue;

                for (int i = 0; i < m; i++)
                {
                    if (table[i, pivotCol] > 0)
                    {
                        double ratio = table[i, cols - 1] / table[i, pivotCol];
                        if (ratio < minRatio)
                        {
                            minRatio = ratio;
                            pivotRow = i;
                        }
                    }
                }

                if (pivotRow == -1)
                    throw new Exception("Целевая функция не ограничена сверху.");

                log.AppendLine($"Выходящая переменная: x{basis[pivotRow] + 1}");
                log.AppendLine($"Разрешающий элемент: {table[pivotRow, pivotCol]:0.###}");
                log.AppendLine();

                basis[pivotRow] = pivotCol;

                double pivot = table[pivotRow, pivotCol];

                for (int j = 0; j < cols; j++)
                    table[pivotRow, j] /= pivot;

                for (int i = 0; i < rows; i++)
                {
                    if (i == pivotRow) continue;

                    double factor = table[i, pivotCol];
                    for (int j = 0; j < cols; j++)
                        table[i, j] -= factor * table[pivotRow, j];
                }

                log.AppendLine("Симплекс-таблица после преобразования:");
                log.AppendLine(TableToString(table, m, cols));
                log.AppendLine(new string('-', 60));

                iteration++;
                if (iteration > 100)
                    throw new Exception("Слишком много итераций.");
            }

            double[] solution = new double[n];
            for (int i = 0; i < m; i++)
            {
                if (basis[i] < n)
                    solution[basis[i]] = table[i, cols - 1];
            }

            double optimalValue = table[m, cols - 1];

            log.AppendLine("Итоговое решение:");
            for (int j = 0; j < n; j++)
                log.AppendLine($"x{j + 1} = {solution[j]:0.###}");

            log.AppendLine($"Fmax = {optimalValue:0.###}");

            return new SimplexResult
            {
                Solution = solution,
                OptimalValue = optimalValue,
                Log = log.ToString()
            };
        }

        private string TableToString(double[,] table, int m, int cols)
        {
            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < m + 1; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    sb.Append($"{table[i, j],10:0.###}");
                }
                sb.AppendLine();
            }

            return sb.ToString();
        }

        private DataTable BuildResultTable(double[] solution, double optimalValue)
        {
            DataTable dt = new DataTable();
            dt.Columns.Add("Переменная");
            dt.Columns.Add("Значение");

            for (int i = 0; i < solution.Length; i++)
            {
                DataRow row = dt.NewRow();
                row["Переменная"] = $"x{i + 1}";
                row["Значение"] = solution[i].ToString("0.###");
                dt.Rows.Add(row);
            }

            DataRow finalRow = dt.NewRow();
            finalRow["Переменная"] = "Fmax";
            finalRow["Значение"] = optimalValue.ToString("0.###");
            dt.Rows.Add(finalRow);

            return dt;
        }

        private void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (lastResultTable == null)
                {
                    MessageBox.Show("Сначала решите задачу.");
                    return;
                }

                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Filter = "CSV file (*.csv)|*.csv",
                    FileName = "simplex_result.csv"
                };

                if (saveFileDialog.ShowDialog() != true)
                    return;

                StringBuilder sb = new StringBuilder();

                for (int i = 0; i < lastResultTable.Columns.Count; i++)
                {
                    sb.Append(lastResultTable.Columns[i].ColumnName);
                    if (i < lastResultTable.Columns.Count - 1)
                        sb.Append(";");
                }
                sb.AppendLine();

                foreach (DataRow row in lastResultTable.Rows)
                {
                    for (int i = 0; i < lastResultTable.Columns.Count; i++)
                    {
                        sb.Append(row[i]?.ToString());
                        if (i < lastResultTable.Columns.Count - 1)
                            sb.Append(";");
                    }
                    sb.AppendLine();
                }

                sb.AppendLine();
                sb.AppendLine("Лог решения");
                sb.AppendLine(LogTextBox.Text.Replace(Environment.NewLine, " "));

                File.WriteAllText(saveFileDialog.FileName, sb.ToString(), Encoding.UTF8);
                MessageBox.Show("Экспорт выполнен успешно.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка экспорта: " + ex.Message);
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            VariablesCountTextBox.Clear();
            ConstraintsCountTextBox.Clear();

            ObjectivePanel.Children.Clear();
            ConstraintsGrid.Children.Clear();
            ConstraintsGrid.RowDefinitions.Clear();
            ConstraintsGrid.ColumnDefinitions.Clear();

            ResultDataGrid.ItemsSource = null;
            AnswerTextBlock.Text = "Ответ: ";
            LogTextBox.Clear();

            objectiveBoxes = null;
            constraintBoxes = null;
            rhsBoxes = null;
            lastSolution = null;
            lastOptimalValue = 0;
            lastResultTable = null;
        }

        private class SimplexResult
        {
            public double[] Solution { get; set; }
            public double OptimalValue { get; set; }
            public string Log { get; set; }
        }
    }
}