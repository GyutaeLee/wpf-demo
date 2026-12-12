using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.Serialization;
using System.Windows;
using Microsoft.Win32;
using WpfDemo.Monitoring;

namespace WpfDemo.StructuredText
{
    public partial class StEditorWindow : Window
    {
        private const string ProjectFilter = "Structured Text 프로젝트 (*.stproj)|*.stproj";
        private readonly StEditorViewModel _model;
        private readonly HttpSimulatorApi _api;
        private readonly string _initialProjectPath;

        public StEditorWindow(string apiAddress, string initialProjectPath = null)
        {
            InitializeComponent();
            _initialProjectPath = initialProjectPath;
            _api = new HttpSimulatorApi(apiAddress);
            _model = new StEditorViewModel(_api);
            DataContext = _model;
            var workArea = SystemParameters.WorkArea;
            MinWidth = Math.Min(MinWidth, workArea.Width);
            MinHeight = Math.Min(MinHeight, workArea.Height);
            Width = Math.Min(Width, workArea.Width);
            Height = Math.Min(Height, workArea.Height);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            if (_initialProjectPath == null) OpenExample(sender, e);
            else LoadProject(_initialProjectPath);
        }

        private void OpenExample(object sender, RoutedEventArgs e)
        {
            if (!ConfirmDiscard()) return;
            RunFileAction("예제 열기", () => _model.Load(StProjectFile.OpenExample(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "examples", "room-controller")), null));
        }

        private void OpenMonitor(object sender, RoutedEventArgs e)
        {
            if (!_model.CanMonitor) return;
            var monitor = new MonitorViewModel(_model.ProjectName, _model.VerifiedBindings);
            new MonitorWindow(monitor, new SimulatorFeed(_api)) { Owner = this }.ShowDialog();
        }

        private void OpenProject(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Title = "ST 프로젝트 열기", Filter = ProjectFilter, CheckFileExists = true };
            if (dialog.ShowDialog(this) != true || !ConfirmDiscard()) return;
            LoadProject(dialog.FileName);
        }

        private void LoadProject(string path) =>
            RunFileAction("프로젝트 열기", () => _model.Load(StProjectFile.Open(path), path));

        private void SaveProject(object sender, RoutedEventArgs e)
        {
            if (_model.ProjectPath == null) SaveAs(sender, e);
            else Save(_model.ProjectPath);
        }

        private void SaveAs(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = "ST 프로젝트 저장", Filter = ProjectFilter, DefaultExt = ".stproj", AddExtension = true,
                FileName = Path.GetFileNameWithoutExtension(_model.SourceFile) + ".stproj"
            };
            if (dialog.ShowDialog(this) == true) Save(dialog.FileName);
        }

        private void Save(string path)
        {
            MappingGrid.CommitEdit();
            MappingGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
            RunFileAction("프로젝트 저장", () => _model.Save(path));
        }

        private void GoToDiagnostic(object sender, RoutedEventArgs e)
        {
            var diagnostic = (StEditorDiagnostic)((FrameworkElement)sender).DataContext;
            if (diagnostic.Start >= 0)
            {
                var index = diagnostic.Start;
                var length = diagnostic.Length;
                var line = SourceEditor.GetLineIndexFromCharacterIndex(index);
                SourceEditor.Focus();
                if (line >= 0) SourceEditor.ScrollToLine(line);
                SourceEditor.Select(index, length);
            }
            else if (diagnostic.Row >= 0)
            {
                var row = _model.Mappings[diagnostic.Row];
                MappingGrid.SelectedItem = row;
                MappingGrid.ScrollIntoView(row);
                MappingGrid.Focus();
            }
        }

        private void OnClosing(object sender, CancelEventArgs e) => e.Cancel = !ConfirmDiscard();

        private bool ConfirmDiscard() => !_model.IsDirty ||
            MessageBox.Show(this, "저장되지 않은 변경을 버릴까요?", "제어 프로젝트",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

        private void RunFileAction(string action, Action run)
        {
            try { run(); }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException ||
                error is SerializationException || error is System.Text.DecoderFallbackException ||
                error is System.Text.EncoderFallbackException)
            {
                MessageBox.Show(this, $"{action} 실패\n{error.Message}", "제어 프로젝트",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
