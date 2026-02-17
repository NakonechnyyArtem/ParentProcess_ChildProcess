using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace ParentProcess
{
    public partial class MainWindow : Window
    {
        private Process _childProcess;
        private readonly DispatcherTimer _processCheckTimer;

        public MainWindow()
        {
            InitializeComponent();

            // Отображаем ID текущего процесса
            DisplayCurrentProcessInfo();

            // Настраиваем таймер для проверки состояния дочернего процесса
            _processCheckTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _processCheckTimer.Tick += ProcessCheckTimer_Tick;
            _processCheckTimer.Start();

            // Добавляем запись о запуске
            AddToEventLog("Приложение запущено");
        }

        private void DisplayCurrentProcessInfo()
        {
            using (Process currentProcess = Process.GetCurrentProcess())
            {
                ParentProcessIdTextBlock.Text = currentProcess.Id.ToString();
                ParentProcessNameTextBlock.Text = currentProcess.ProcessName + ".exe";
            }
        }

        private void ProcessCheckTimer_Tick(object sender, EventArgs e)
        {
            // Проверяем, запущен ли еще дочерний процесс
            if (_childProcess != null)
            {
                try
                {
                    // Проверяем, не завершился ли процесс
                    if (_childProcess.HasExited)
                    {
                        // Процесс завершился
                        Dispatcher.Invoke(() =>
                        {
                            ChildProcessIdTextBlock.Text = "Не запущен";
                            ChildProcessStatusTextBlock.Text = "Завершен";
                            ChildProcessStartTimeTextBlock.Text = "-";
                            StartChildButton.IsEnabled = true;
                            StopChildButton.IsEnabled = false;

                            AddToEventLog($"Дочерний процесс (PID: {_childProcess.Id}) завершился");

                            _childProcess.Dispose();
                            _childProcess = null;
                        });
                    }
                }
                catch (Exception ex)
                {
                    // Процесс больше не доступен
                    Dispatcher.Invoke(() =>
                    {
                        ChildProcessIdTextBlock.Text = "Не запущен";
                        ChildProcessStatusTextBlock.Text = "Ошибка";
                        StartChildButton.IsEnabled = true;
                        StopChildButton.IsEnabled = false;

                        AddToEventLog($"Ошибка при проверке процесса: {ex.Message}");

                        _childProcess = null;
                    });
                }
            }
        }

        private void StartChildButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Проверяем, не запущен ли уже процесс
                if (_childProcess != null && !_childProcess.HasExited)
                {
                    MessageBox.Show("Дочерний процесс уже запущен!",
                                  "Предупреждение",
                                  MessageBoxButton.OK,
                                  MessageBoxImage.Warning);
                    return;
                }

                // Путь к дочернему приложению
                // Предполагается, что ChildProcess.exe находится в той же папке
                string childProcessPath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "ChildProcess.exe");

                // Если файл не найден в текущей папке, ищем в папке на уровень выше
                if (!File.Exists(childProcessPath))
                {
                    childProcessPath = Path.Combine(
                        Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory).Parent.Parent.FullName,
                        "ChildProcess",
                        "bin",
                        "Debug",
                        "ChildProcess.exe");
                }

                if (!File.Exists(childProcessPath))
                {
                    MessageBox.Show($"Не найден исполняемый файл дочернего процесса: {childProcessPath}\n\n" +
                                  "Убедитесь, что проект ChildProcess собран и находится в той же папке, " +
                                  "что и родительское приложение, или укажите правильный путь.",
                                  "Ошибка",
                                  MessageBoxButton.OK,
                                  MessageBoxImage.Error);
                    return;
                }

                // Запускаем дочерний процесс
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = childProcessPath,
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Normal
                };

                _childProcess = Process.Start(startInfo);

                if (_childProcess != null)
                {
                    // Обновляем информацию о дочернем процессе
                    ChildProcessIdTextBlock.Text = _childProcess.Id.ToString();
                    ChildProcessStatusTextBlock.Text = "Запущен";
                    ChildProcessStartTimeTextBlock.Text = _childProcess.StartTime.ToString("HH:mm:ss");

                    StartChildButton.IsEnabled = false;
                    StopChildButton.IsEnabled = true;

                    AddToEventLog($"Дочерний процесс запущен (PID: {_childProcess.Id})");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при запуске дочернего процесса: {ex.Message}",
                              "Ошибка",
                              MessageBoxButton.OK,
                              MessageBoxImage.Error);

                AddToEventLog($"Ошибка запуска: {ex.Message}");
            }
        }

        private void StopChildButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_childProcess != null && !_childProcess.HasExited)
                {
                    // Завершаем дочерний процесс
                    _childProcess.Kill();

                    // Даем время на завершение
                    _childProcess.WaitForExit(3000);

                    AddToEventLog($"Команда на завершение дочернего процесса (PID: {_childProcess.Id}) отправлена");
                }
                else
                {
                    AddToEventLog("Дочерний процесс не запущен или уже завершен");

                    StartChildButton.IsEnabled = true;
                    StopChildButton.IsEnabled = false;
                    ChildProcessIdTextBlock.Text = "Не запущен";
                    ChildProcessStatusTextBlock.Text = "Остановлен";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при завершении дочернего процесса: {ex.Message}",
                              "Ошибка",
                              MessageBoxButton.OK,
                              MessageBoxImage.Error);

                AddToEventLog($"Ошибка завершения: {ex.Message}");
            }
        }

        private void AddToEventLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                EventLogListBox.Items.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

                // Прокручиваем к последнему элементу
                if (EventLogListBox.Items.Count > 0)
                {
                    EventLogListBox.ScrollIntoView(EventLogListBox.Items[EventLogListBox.Items.Count - 1]);
                }
            });
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // При закрытии родительского приложения завершаем дочерний процесс
            if (_childProcess != null && !_childProcess.HasExited)
            {
                var result = MessageBox.Show("Дочерний процесс все еще запущен. Завершить его?",
                                            "Подтверждение",
                                            MessageBoxButton.YesNo,
                                            MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        _childProcess.Kill();
                        _childProcess.WaitForExit(2000);
                    }
                    catch { /* Игнорируем ошибки при завершении */ }
                }
            }

            if (_processCheckTimer != null)
            {
                _processCheckTimer.Stop();
                _processCheckTimer.Tick -= ProcessCheckTimer_Tick;
            }

            base.OnClosing(e);
        }
    }
}