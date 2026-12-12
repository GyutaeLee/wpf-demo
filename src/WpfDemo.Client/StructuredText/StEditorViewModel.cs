using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace WpfDemo.StructuredText
{
    internal sealed class StEditorViewModel : INotifyPropertyChanged
    {
        private readonly HttpSimulatorApi _api;
        private StProject _project;
        private string _fileRevision;
        private StBindings _bindings;
        private SimulatorSnapshot _snapshot;
        private string _source = "";
        private bool _isLoadingSnapshot;
        private bool _hasSnapshotEvaluation;
        private string _snapshotStatus = "가상 입력을 가져올 수 있습니다.";
        private string _evaluationStatus = "프로젝트를 열어 주세요.";

        public StEditorViewModel(HttpSimulatorApi api)
        {
            _api = api;
            RunCasesCommand = new RelayCommand(RunCases, () => CanRun && _project.Cases.Length > 0);
            RunSnapshotCommand = new RelayCommand(RunSnapshot, () => CanRun && _snapshot != null);
            FetchSnapshotCommand = new AsyncRelayCommand(FetchSnapshotAsync, () => HasProject && !_isLoadingSnapshot);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public ObservableCollection<StMappingRow> Mappings { get; } = new ObservableCollection<StMappingRow>();
        public ObservableCollection<StEditorDiagnostic> Diagnostics { get; } = new ObservableCollection<StEditorDiagnostic>();
        public ObservableCollection<StEvaluationRow> Results { get; } = new ObservableCollection<StEvaluationRow>();
        public RelayCommand RunCasesCommand { get; }
        public RelayCommand RunSnapshotCommand { get; }
        public AsyncRelayCommand FetchSnapshotCommand { get; }
        public bool HasProject => _project != null;
        public bool IsDirty { get; private set; }
        public string ProjectPath { get; private set; }
        public string ProjectName => _project?.Name ?? "제어 프로젝트";
        public string SourceFile => _project?.SourceFile ?? "Structured Text";
        public string DocumentStatus => !HasProject ? "예제를 열거나 저장된 프로젝트를 선택하세요."
            : (ProjectPath == null ? "예제 프로젝트" : Path.GetFileName(ProjectPath)) + (IsDirty ? " · 저장되지 않은 변경" : "");
        public string SnapshotStatus => _snapshotStatus;
        public string EvaluationStatus => _evaluationStatus;
        public StBindings VerifiedBindings { get; private set; }
        public bool CanMonitor => VerifiedBindings != null;
        public string MonitorHint => CanMonitor ? "현재 코드와 신호 연결로 모니터를 엽니다."
            : "온도 알림 출력을 연결하고 저장된 사례를 모두 통과해야 합니다.";
        private bool CanRun => _bindings != null && _bindings.Issues.Count == 0;

        public string Source
        {
            get => _source;
            set
            {
                if (!HasProject || _source == value) return;
                _source = value;
                OnChanged(nameof(Source));
                DocumentEdited();
            }
        }

        public void Load(StProjectDocument document, string path)
        {
            ProjectPath = path == null ? null : Path.GetFullPath(path);
            _fileRevision = document.Revision;
            _project = document.Project;
            _source = document.Source;
            IsDirty = false;
            Mappings.Clear();
            foreach (var mapping in _project.Mappings)
                Mappings.Add(new StMappingRow(mapping, DocumentEdited));
            OnChanged(nameof(HasProject));
            OnChanged(nameof(ProjectName));
            OnChanged(nameof(Source));
            OnChanged(nameof(SourceFile));
            OnChanged(nameof(DocumentStatus));
            RefreshAnalysis();
        }

        public void Save(string path)
        {
            if (!HasProject) return;
            var fullPath = Path.GetFullPath(path);
            var expectedRevision = string.Equals(fullPath, ProjectPath, StringComparison.OrdinalIgnoreCase)
                ? _fileRevision : null;
            _fileRevision = StProjectFile.Save(fullPath, new StProjectDocument(_project, _source), expectedRevision);
            ProjectPath = fullPath;
            IsDirty = false;
            OnChanged(nameof(DocumentStatus));
        }

        private void DocumentEdited()
        {
            IsDirty = true;
            OnChanged(nameof(DocumentStatus));
            RefreshAnalysis();
        }

        private void RefreshAnalysis()
        {
            SetVerifiedBindings(null);
            Results.Clear();
            _hasSnapshotEvaluation = false;
            Diagnostics.Clear();
            var compilation = StCompiler.Compile(_source);
            _bindings = compilation.Program == null ? null : new StBindings(compilation.Program, _project.Mappings);
            if (compilation.Diagnostic != null)
                Diagnostics.Add(new StEditorDiagnostic(compilation.Diagnostic));
            if (_bindings != null)
            {
                foreach (var issue in _bindings.Issues)
                {
                    var declaration = issue.Declaration;
                    Diagnostics.Add(declaration == null ? new StEditorDiagnostic(issue) :
                        new StEditorDiagnostic(new StDiagnostic("매핑", issue.Message, _source,
                            declaration.Start, declaration.Name.Length)));
                }
            }

            _evaluationStatus = Diagnostics.Count == 0 ? "검사 통과 · 미평가" : "진단을 확인해 주세요.";
            OnChanged(nameof(EvaluationStatus));
            RaiseCommands();
        }

        private void RunCases()
        {
            if (!CanRun) return;
            Results.Clear();
            _hasSnapshotEvaluation = false;
            var passed = 0;
            foreach (var test in _project.Cases)
            {
                SignalValue[] outputs = null;
                try
                {
                    outputs = _bindings.Evaluate(test.Inputs);
                    var matches = StBindings.MatchesExpected(outputs, test.Expected);
                    if (matches) passed++;
                    Results.Add(new StEvaluationRow(test.Name, test.Inputs, outputs, test.Expected, matches ? "통과" : "실패"));
                }
                catch (InvalidDataException error)
                {
                    Results.Add(new StEvaluationRow(test.Name, test.Inputs, outputs, test.Expected, error.Message));
                }
            }

            var verified = passed > 0 && passed == _project.Cases.Length &&
                _project.Mappings.Any(mapping => mapping.SignalId == "room.warning");
            SetVerifiedBindings(verified ? _bindings : null);
            _evaluationStatus = $"저장된 사례 · {passed}/{_project.Cases.Length} 통과";
            OnChanged(nameof(EvaluationStatus));
        }

        private void SetVerifiedBindings(StBindings bindings)
        {
            VerifiedBindings = bindings;
            OnChanged(nameof(CanMonitor));
            OnChanged(nameof(MonitorHint));
        }

        private void RunSnapshot()
        {
            if (!CanRun || _snapshot == null) return;
            Results.Clear();
            _hasSnapshotEvaluation = true;
            try
            {
                var outputs = _bindings.Evaluate(_snapshot.Inputs);
                Results.Add(new StEvaluationRow("가상 장비", _snapshot.Inputs, outputs, null, "평가 완료"));
                _evaluationStatus = "가상 장비 스냅샷 · 평가 완료";
            }
            catch (InvalidDataException error)
            {
                _evaluationStatus = error.Message;
            }
            OnChanged(nameof(EvaluationStatus));
        }

        internal async Task FetchSnapshotAsync()
        {
            if (_isLoadingSnapshot) return;
            _isLoadingSnapshot = true;
            _snapshot = null;
            if (_hasSnapshotEvaluation)
            {
                Results.Clear();
                _hasSnapshotEvaluation = false;
                _evaluationStatus = CanRun ? "검사 통과 · 미평가" : "진단을 확인해 주세요.";
                OnChanged(nameof(EvaluationStatus));
            }
            _snapshotStatus = "가상 입력을 가져오는 중…";
            OnChanged(nameof(SnapshotStatus));
            RaiseCommands();

            try
            {
                _snapshot = await _api.GetSnapshotAsync(CancellationToken.None);
                var utc = DateTimeOffset.Parse(_snapshot.CapturedAtUtc, CultureInfo.InvariantCulture).ToUniversalTime();
                _snapshotStatus = $"가상 입력 받음 · {utc:HH:mm:ss} UTC";
            }
            catch (Exception error) when (error is HttpRequestException || error is IOException || error is InvalidDataException ||
                error is OperationCanceledException || error is SerializationException)
            {
                _snapshotStatus = "가상 입력을 가져오지 못했습니다. 다시 시도해 주세요.";
            }
            finally
            {
                _isLoadingSnapshot = false;
                OnChanged(nameof(SnapshotStatus));
                RaiseCommands();
            }
        }

        private void RaiseCommands()
        {
            RunCasesCommand.RaiseCanExecuteChanged();
            RunSnapshotCommand.RaiseCanExecuteChanged();
            FetchSnapshotCommand.RaiseCanExecuteChanged();
        }

        private void OnChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    internal sealed class StMappingRow : INotifyPropertyChanged
    {
        private readonly StMapping _mapping;
        private readonly Action _edited;

        public StMappingRow(StMapping mapping, Action edited)
        {
            _mapping = mapping;
            _edited = edited;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private SimulatorSignal Signal => SimulatorSignals.All.FirstOrDefault(item => item.Id == SignalId);
        public string Direction => Signal?.Direction ?? "—";
        public string Type => Signal?.TypeLabel ?? "—";

        public string SignalId
        {
            get => _mapping.SignalId;
            set
            {
                if (_mapping.SignalId == value) return;
                _mapping.SignalId = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SignalId)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Direction)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Type)));
                _edited();
            }
        }

        public string Symbol
        {
            get => _mapping.Symbol;
            set
            {
                if (_mapping.Symbol == value) return;
                _mapping.Symbol = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Symbol)));
                _edited();
            }
        }
    }

    internal sealed class StEditorDiagnostic
    {
        public StEditorDiagnostic(StDiagnostic diagnostic)
        {
            Kind = diagnostic.Kind;
            Location = $"{diagnostic.Line}행 {diagnostic.Column}열";
            Message = diagnostic.Message;
            Start = diagnostic.Start;
            Length = diagnostic.Length;
            Row = -1;
        }

        public StEditorDiagnostic(StMappingIssue issue)
        {
            Kind = "매핑";
            Location = issue.Row >= 0 ? $"{issue.Row + 1}번 연결" : "가상 I/O";
            Message = issue.Message;
            Start = -1;
            Row = issue.Row;
        }

        public string Kind { get; }
        public string Location { get; }
        public string Message { get; }
        public int Start { get; }
        public int Length { get; }
        public int Row { get; }
    }

    internal sealed class StEvaluationRow
    {
        public StEvaluationRow(string name, SignalValue[] inputs, SignalValue[] actual, SignalValue[] expected, string status)
        {
            Name = name;
            Inputs = Format(inputs);
            Actual = Format(actual);
            Expected = Format(expected);
            Status = status;
        }

        public string Name { get; }
        public string Inputs { get; }
        public string Actual { get; }
        public string Expected { get; }
        public string Status { get; }

        private static string Format(SignalValue[] values) => values == null ? "—" :
            string.Join(" · ", values.Select(value => value == null ? "—" : $"{value.SignalId}: {value.DisplayValue()}"));
    }
}
