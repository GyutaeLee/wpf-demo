using System;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WpfDemo.Monitoring
{
    public partial class MonitorWindow : Window
    {
        private readonly MonitorViewModel _model;
        private readonly SimulatorFeed _feed;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        internal MonitorWindow(MonitorViewModel model, SimulatorFeed feed)
        {
            InitializeComponent();
            _model = model;
            _feed = feed;
            DataContext = model;
            var area = SystemParameters.WorkArea;
            MinWidth = Math.Min(MinWidth, area.Width);
            MinHeight = Math.Min(MinHeight, area.Height);
            Width = Math.Min(Width, area.Width);
            Height = Math.Min(Height, area.Height);
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            _model.PropertyChanged += ReadingChanged;
            try { await _model.RunAsync(_feed, _lifetime.Token); }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
            finally { _lifetime.Dispose(); }
        }

        private void OnClosed(object sender, EventArgs e)
        {
            _model.PropertyChanged -= ReadingChanged;
            _lifetime.Cancel();
        }

        private void ReadingChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MonitorViewModel.Temperatures) ||
                e.PropertyName == nameof(MonitorViewModel.IsLive)) DrawTrend();
        }

        private void OnPlotSizeChanged(object sender, SizeChangedEventArgs e) => DrawTrend();

        private void DrawTrend()
        {
            var values = _model.Temperatures;
            var points = new PointCollection();
            if (_model.IsLive)
            {
                for (var i = 0; i < values.Count; i++)
                {
                    double x = i * Plot.ActualWidth / 29;
                    double y = (31 - values[i]) * Plot.ActualHeight / 2;
                    if (i > 0) points.Add(new Point(x, points[points.Count - 1].Y));
                    points.Add(new Point(x, y));
                }
            }
            Trace.Points = points;
            Latest.Visibility = points.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (points.Count == 0) return;
            var last = points[points.Count - 1];
            Canvas.SetLeft(Latest, last.X - Latest.Width / 2);
            Canvas.SetTop(Latest, last.Y - Latest.Height / 2);
        }
    }
}
