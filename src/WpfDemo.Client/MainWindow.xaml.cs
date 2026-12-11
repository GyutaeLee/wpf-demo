using System;
using System.Windows;
using WpfDemo.StructuredText;

namespace WpfDemo
{
    public partial class MainWindow : Window
    {
        private readonly string _apiAddress;
        private StEditorWindow _editor;

        public MainWindow(string apiAddress)
        {
            InitializeComponent();
            _apiAddress = apiAddress;
            // WorkArea uses WPF units. A scaled display may have less space than the default size.
            var workArea = SystemParameters.WorkArea;
            MinWidth = Math.Min(MinWidth, workArea.Width);
            MinHeight = Math.Min(MinHeight, workArea.Height);
            Width = Math.Min(Width, workArea.Width);
            Height = Math.Min(Height, workArea.Height);
        }

        private void OpenProjectEditor(object sender, RoutedEventArgs e)
        {
            if (_editor != null)
            {
                if (_editor.WindowState == WindowState.Minimized) _editor.WindowState = WindowState.Normal;
                _editor.Activate();
                return;
            }

            _editor = new StEditorWindow(_apiAddress) { Owner = this };
            _editor.Closed += (window, args) => _editor = null;
            _editor.Show();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            _editor?.Close();
            e.Cancel = _editor != null;
            base.OnClosing(e);
        }
    }
}
