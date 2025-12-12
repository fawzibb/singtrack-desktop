using System;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Collections.Generic;


namespace SigTrackManager
{
    public partial class MainWindow : Window
    {
        private Process _serverProcess;
        private Process _ngrokProcess;

        private readonly string serverExePath = @"C:\Users\User\source\repos\SigTrack.Server\SigTrack.Server\bin\Debug\net8.0\SigTrack.Server.exe";
        private readonly string ngrokCommand = @"C:\ngrok\ngrok.exe";
        private readonly string ngrokArgs = "http --url=amazed-directly-crawdad.ngrok-free.app 8080";
        private readonly string serverUrl = "http://localhost:8080";

        public MainWindow()
        {
            InitializeComponent();
        }

        private void StartServer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if ((_serverProcess == null || _serverProcess.HasExited) &&
                    (_ngrokProcess == null || _ngrokProcess.HasExited))
                {
                    // Start the local server
                    _serverProcess = new Process();
                    _serverProcess.StartInfo.FileName = serverExePath;
                    _serverProcess.StartInfo.UseShellExecute = false;
                    _serverProcess.StartInfo.CreateNoWindow = true;
                    _serverProcess.StartInfo.RedirectStandardOutput = true;
                    _serverProcess.StartInfo.RedirectStandardError = true;

                    _serverProcess.OutputDataReceived += (s, ev) =>
                    {
                        if (!string.IsNullOrEmpty(ev.Data))
                            Dispatcher.Invoke(() => LogsTextBox.AppendText(ev.Data + Environment.NewLine));
                    };

                    _serverProcess.ErrorDataReceived += (s, ev) =>
                    {
                        if (!string.IsNullOrEmpty(ev.Data))
                            Dispatcher.Invoke(() => LogsTextBox.AppendText("[ERROR] " + ev.Data + Environment.NewLine));
                    };

                    _serverProcess.Start();
                    _serverProcess.BeginOutputReadLine();
                    _serverProcess.BeginErrorReadLine();


                    // Start ngrok
                    _ngrokProcess = new Process();
                    _ngrokProcess.StartInfo.FileName = ngrokCommand;
                    _ngrokProcess.StartInfo.Arguments = ngrokArgs;
                    _ngrokProcess.StartInfo.UseShellExecute = false;
                    _ngrokProcess.StartInfo.CreateNoWindow = true;
                    _ngrokProcess.StartInfo.RedirectStandardOutput = true;
                    _ngrokProcess.StartInfo.RedirectStandardError = true;

                    _ngrokProcess.OutputDataReceived += (s, ev) =>
                    {
                        if (!string.IsNullOrEmpty(ev.Data))
                            Dispatcher.Invoke(() => LogsTextBox.AppendText("[NGROK] " + ev.Data + Environment.NewLine));
                    };

                    _ngrokProcess.ErrorDataReceived += (s, ev) =>
                    {
                        if (!string.IsNullOrEmpty(ev.Data))
                            Dispatcher.Invoke(() => LogsTextBox.AppendText("[NGROK ERROR] " + ev.Data + Environment.NewLine));
                    };

                    _ngrokProcess.Start();
                    _ngrokProcess.BeginOutputReadLine();
                    _ngrokProcess.BeginErrorReadLine();

                    MessageBox.Show("🚀 Server + Ngrok started successfully!");
                    link.Text = "https://amazed-directly-crawdad.ngrok-free.app";
                }
                else
                {
                    MessageBox.Show("⚠️ Server or Ngrok is already running.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error starting server or ngrok: {ex.Message}");
            }
        }
        private void OpenStats_Click(object sender, RoutedEventArgs e)
        {
            var win = new StatsWindow();
            win.Show();
        }

        private void StopServer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_serverProcess != null && !_serverProcess.HasExited)
                {
                    _serverProcess.Kill();
                    _serverProcess.Dispose();
                    _serverProcess = null;
                }

                if (_ngrokProcess != null && !_ngrokProcess.HasExited)
                {
                    _ngrokProcess.Kill();
                    _ngrokProcess.Dispose();
                    _ngrokProcess = null;
                }

                MessageBox.Show("🛑 Server + Ngrok stopped successfully!");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error stopping server: {ex.Message}");
            }
        }

        private async void RefreshLogs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    string logs = await client.GetStringAsync($"{serverUrl}/logs");
                    LogsTextBox.Text = logs;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error fetching logs: {ex.Message}");
            }
        }

        private void link_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {

        }
        private void CopyLink_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(link.Text))
            {
                Clipboard.SetText(link.Text);
                MessageBox.Show("🔗 Link copied to clipboard!", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("⚠ No link available to copy.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

    }
}
