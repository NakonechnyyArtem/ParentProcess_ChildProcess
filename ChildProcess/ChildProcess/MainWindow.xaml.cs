using System;
using System.Diagnostics;
using System.Management;
using System.Windows;

namespace ChildProcess
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            // Отображаем информацию о процессе при запуске
            DisplayProcessInfo();

            // Добавляем обработчик закрытия окна
            this.Closing += MainWindow_Closing;
        }

        private void DisplayProcessInfo()
        {
            using (Process currentProcess = Process.GetCurrentProcess())
            {
                // Отображаем ID текущего процесса
                ProcessIdTextBlock.Text = currentProcess.Id.ToString();
                ProcessNameTextBlock.Text = currentProcess.ProcessName + ".exe";
                StartTimeTextBlock.Text = currentProcess.StartTime.ToString("yyyy-MM-dd HH:mm:ss");

                // Пытаемся найти родительский процесс
                FindParentProcess(currentProcess.Id);
            }
        }

        private void FindParentProcess(int childProcessId)
        {
            try
            {
                // Используем WMI для получения родительского процесса
                string query = $"SELECT * FROM Win32_Process WHERE ProcessId = {childProcessId}";

                using (var searcher = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        object parentIdObj = obj["ParentProcessId"];
                        if (parentIdObj != null)
                        {
                            int parentId = Convert.ToInt32(parentIdObj);

                            try
                            {
                                using (var parentProcess = Process.GetProcessById(parentId))
                                {
                                    ParentProcessIdTextBlock.Text = $"{parentId} ({parentProcess.ProcessName}.exe)";
                                }
                            }
                            catch
                            {
                                ParentProcessIdTextBlock.Text = $"{parentId} (недоступен)";
                            }

                            return;
                        }
                    }
                }

                ParentProcessIdTextBlock.Text = "Не найден";
            }
            catch (Exception ex)
            {
                ParentProcessIdTextBlock.Text = "Ошибка поиска";
                Debug.WriteLine($"Ошибка при поиске родительского процесса: {ex.Message}");
            }
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Обновляем статус при закрытии
            StatusTextBlock.Text = "Процесс завершается...";
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            // Дополнительная логика при закрытии
            Debug.WriteLine($"Дочерний процесс (PID: {Process.GetCurrentProcess().Id}) завершен");
        }
    }
}