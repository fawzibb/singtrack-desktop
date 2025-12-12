using OxyPlot;
using OxyPlot.Annotations;
using OxyPlot.Axes;
using OxyPlot.Series;
using OxyPlot.Wpf;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SigTrackManager
{
    public partial class StatsWindow : Window
    {
        // =========================
        // Modes
        // =========================
        private enum StatsMode
        {
            Users,
            Villages
        }

        private StatsMode currentMode = StatsMode.Users;
        private int selectedDays = 1;

        private readonly string dataFolder =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");

        // =========================
        // GeoNames (Lebanon)
        // =========================
        private class GeoVillage
        {
            public string Name { get; set; }
            public double Lat { get; set; }
            public double Lon { get; set; }
        }

        private List<GeoVillage> _geoVillages = new();

        // =========================
        // Constructor
        // =========================
        public StatsWindow()
        {
            InitializeComponent();

            LoadGeoNamesLebanon();

            StatsChart.Controller = new PlotController();
            StatsChart.Controller.UnbindAll();

            StatsChart.Controller.BindMouseDown(
                OxyMouseButton.Left,
                OxyPlot.PlotCommands.PanAt);

            StatsChart.MouseWheel += StatsChart_MouseWheel;

            LoadCurrentStats();
        }

        // =========================
        // Buttons (Users untouched)
        // =========================
        private void Users_Click(object sender, RoutedEventArgs e)
        {
            currentMode = StatsMode.Users;
            LoadCurrentStats();
        }

        private void Villages_Click(object sender, RoutedEventArgs e)
        {
            currentMode = StatsMode.Villages;
            LoadCurrentStats();
        }

        private void Filter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn &&
                int.TryParse(btn.Tag.ToString(), out int days))
            {
                selectedDays = days;
                LoadCurrentStats();
            }
        }

        // =========================
        // Loader
        // =========================
        private void LoadCurrentStats()
        {
            if (currentMode == StatsMode.Users)
                LoadAllUsersStats(); // ❌ لا نلمسه
            else
                LoadAreasStats();
        }

        // =========================
        // USERS (كما هو)
        // =========================
        private void LoadAllUsersStats()
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var maxAge = selectedDays * 24L * 60 * 60 * 1000;

            var result = new Dictionary<string, double>();

            foreach (var file in Directory.GetFiles(dataFolder, "*_signals.txt"))
            {
                var userName = Path.GetFileNameWithoutExtension(file)
                                   .Replace("_signals", "");

                var rssiValues = new List<int>();

                foreach (var line in File.ReadLines(file))
                {
                    try
                    {
                        var json = JsonDocument.Parse(line).RootElement;

                        if (json.GetProperty("NetworkType").GetString() == "WiFi")
                            continue;

                        int rssi = json.GetProperty("Rssi").GetInt32();
                        if (rssi < -120 || rssi > -50) continue;

                        long ts = json.GetProperty("Timestamp").GetInt64();
                        if (now - ts > maxAge) continue;

                        rssiValues.Add(rssi);
                    }
                    catch { }
                }

                if (rssiValues.Count > 0)
                    result[userName] = rssiValues.Average();
            }

            RenderChart(result, "Signal Strength – Users (%)", OxyColors.Cyan);
        }

        // =========================
        // VILLAGES (GeoNames – عربي)
        // =========================
        private void LoadAreasStats()
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var maxAge = selectedDays * 24L * 60 * 60 * 1000;

            var areaSignals = new Dictionary<string, List<int>>();

            foreach (var file in Directory.GetFiles(dataFolder, "*_signals.txt"))
            {
                foreach (var line in File.ReadLines(file))
                {
                    try
                    {
                        var json = JsonDocument.Parse(line).RootElement;

                        if (json.GetProperty("NetworkType").GetString() == "WiFi")
                            continue;

                        int rssi = json.GetProperty("Rssi").GetInt32();
                        if (rssi < -120 || rssi > -50) continue;

                        long ts = json.GetProperty("Timestamp").GetInt64();
                        if (now - ts > maxAge) continue;

                        double lat = json.GetProperty("Latitude").GetDouble();
                        double lon = json.GetProperty("Longitude").GetDouble();

                        string village = GetNearestVillage(lat, lon);

                        if (!areaSignals.ContainsKey(village))
                            areaSignals[village] = new List<int>();

                        areaSignals[village].Add(rssi);
                    }
                    catch { }
                }
            }

            var finalData = areaSignals
                .Where(a => a.Value.Count >= 3)
                .ToDictionary(a => a.Key, a => a.Value.Average());

            if (finalData.Count == 0)
            {
                MessageBox.Show("لا توجد بيانات مناطق");
                return;
            }

            RenderChart(finalData, "Signal Strength – Villages (%)", OxyColors.Orange);
        }

        // =========================
        // GeoNames Loader (Lebanon)
        // =========================
        private void LoadGeoNamesLebanon()
        {
            if (!File.Exists("LB.txt"))
            {
                MessageBox.Show("ملف LB.txt غير موجود");
                return;
            }

            foreach (var line in File.ReadLines("LB.txt"))
            {
                var p = line.Split('\t');
                if (p.Length < 15) continue;

                string featureClass = p[6];
                if (featureClass != "P") continue; // populated places فقط

                string name = GetArabicName(p[3], p[1]);

                _geoVillages.Add(new GeoVillage
                {
                    Name = name,
                    Lat = double.Parse(p[4], CultureInfo.InvariantCulture),
                    Lon = double.Parse(p[5], CultureInfo.InvariantCulture)
                });
            }
        }

        // =========================
        // Arabic Name Resolver
        // =========================
        private string GetArabicName(string alternates, string fallback)
        {
            if (!string.IsNullOrWhiteSpace(alternates))
            {
                var parts = alternates.Split(',');
                foreach (var p in parts)
                {
                    if (p.Any(c => c >= 0x0600 && c <= 0x06FF))
                        return p;
                }
            }
            return fallback;
        }

        // =========================
        // Nearest Village
        // =========================
        private string GetNearestVillage(double lat, double lon)
        {
            GeoVillage nearest = null;
            double minDist = double.MaxValue;

            foreach (var v in _geoVillages)
            {
                double dLat = lat - v.Lat;
                double dLon = lon - v.Lon;
                double dist = dLat * dLat + dLon * dLon;

                // تجاهل الأماكن البعيدة جدًا (خارج الضيعة)
                if (dist > 0.02) continue; // ~2 كم

                if (dist < minDist)
                {
                    minDist = dist;
                    nearest = v;
                }
            }

            return nearest?.Name ?? "غير معروف";
        }


        // =========================
        // Chart Renderer
        // =========================
        private void RenderChart(
            Dictionary<string, double> data,
            string title,
            OxyColor color)
        {
            const int minRssi = -120;
            const int maxRssi = -50;

            var model = new PlotModel { Title = title };

            var xAxis = new CategoryAxis
            {
                Position = AxisPosition.Bottom,
                Angle = 30,
                Minimum = -0.5,
                Maximum = 5.5,
                IsPanEnabled = true,
                IsZoomEnabled = false
            };

            foreach (var k in data.Keys)
                xAxis.Labels.Add(k);

            var yAxis = new LinearAxis
            {
                Position = AxisPosition.Left,
                Minimum = 0,
                Maximum = 100,
                MajorStep = 10
            };

            model.Axes.Add(xAxis);
            model.Axes.Add(yAxis);

            var series = new StemSeries
            {
                StrokeThickness = 12,
                Color = color
            };

            int i = 0;
            foreach (var kv in data)
            {
                double percent =
                    (kv.Value - minRssi) * 100.0 / (maxRssi - minRssi);

                percent = Math.Clamp(Math.Round(percent), 0, 100);

                // العمود
                series.Points.Add(new DataPoint(i, percent));

                // 🔥 النسبة فوق العمود
                model.Annotations.Add(new TextAnnotation
                {
                    Text = $"{percent}%",
                    TextPosition = new DataPoint(i, percent + 3), // فوق العمود
                    Stroke = OxyColors.Transparent,
                    FontSize = 12,
                    TextColor = OxyColors.Black
                });

                i++;
            }


            model.Series.Add(series);
            StatsChart.Model = model;
            model.InvalidatePlot(true);
        }

        // =========================
        // Scroll
        // =========================
        private void StatsChart_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            var model = StatsChart.Model;
            if (model == null) return;

            var axis = model.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
            if (axis == null) return;

            double step = (axis.ActualMaximum - axis.ActualMinimum) * 1.3;
            axis.Pan(e.Delta > 0 ? -step : step);

            model.InvalidatePlot(false);
            e.Handled = true;
        }
    }
}
