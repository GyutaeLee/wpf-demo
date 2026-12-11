using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace WpfDemo.StructuredText
{
    [DataContract]
    public sealed class StProject
    {
        [DataMember(Name = "schemaVersion", IsRequired = true)] public int SchemaVersion { get; set; }
        [DataMember(Name = "name", IsRequired = true)] public string Name { get; set; }
        [DataMember(Name = "sourceFile", IsRequired = true)] public string SourceFile { get; set; }
        [DataMember(Name = "mappings", IsRequired = true)] public StMapping[] Mappings { get; set; }
        [DataMember(Name = "cases", IsRequired = true)] public StTestCase[] Cases { get; set; }
    }

    [DataContract]
    public sealed class StMapping
    {
        [DataMember(Name = "signalId", IsRequired = true)] public string SignalId { get; set; }
        [DataMember(Name = "symbol", IsRequired = true)] public string Symbol { get; set; }
    }

    [DataContract]
    public sealed class StTestCase
    {
        [DataMember(Name = "name", IsRequired = true)] public string Name { get; set; }
        [DataMember(Name = "inputs", IsRequired = true)] public SignalValue[] Inputs { get; set; }
        [DataMember(Name = "expected", IsRequired = true)] public SignalValue[] Expected { get; set; }
    }

    public sealed class StProjectDocument
    {
        public StProjectDocument(StProject project, string source, string revision = null)
        {
            Project = project;
            Source = source;
            Revision = revision;
        }

        public StProject Project { get; }
        public string Source { get; }
        public string Revision { get; }
    }

    public static class StProjectFile
    {
        private const string ManifestName = "project.json";
        private const int MaxEntryBytes = 262144;
        private const int MaxPackageBytes = 2 * MaxEntryBytes + 65536;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Regex SourceName = new Regex(@"\A[A-Za-z_][A-Za-z_0-9-]*\.st\z", RegexOptions.IgnoreCase);

        public static StProjectDocument Open(string path)
        {
            using (var file = File.OpenRead(path))
            {
                var revision = ReadRevision(file);
                file.Position = 0;
                using (var package = new ZipArchive(file, ZipArchiveMode.Read))
                    return ReadDocument(name =>
                    {
                        var entries = package.Entries.Where(entry => entry.FullName == name).ToArray();
                        if (entries.Length != 1)
                            throw new InvalidDataException("프로젝트에서 파일 한 개를 찾아야 합니다. " + name);
                        return entries[0].Open();
                    }, revision);
            }
        }

        public static StProjectDocument OpenExample(string directory) =>
            ReadDocument(name => File.OpenRead(Path.Combine(directory, name)));

        public static string Save(string path, StProjectDocument document, string expectedRevision = null)
        {
            Validate(document.Project);
            var source = Utf8.GetBytes(document.Source);
            using (var manifest = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(StProject)).WriteObject(manifest, document.Project);
                if (manifest.Length > MaxEntryBytes || source.Length > MaxEntryBytes)
                    throw new InvalidDataException("프로젝트 파일 또는 소스가 너무 큽니다.");

                var fullPath = Path.GetFullPath(path);
                var temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        using (var package = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                        {
                            manifest.Position = 0;
                            using (var entry = package.CreateEntry(ManifestName).Open()) manifest.CopyTo(entry);
                            using (var entry = package.CreateEntry(document.Project.SourceFile).Open())
                                entry.Write(source, 0, source.Length);
                        }
                        file.Flush(true);
                    }

                    string revision;
                    using (var temporaryFile = File.OpenRead(temporaryPath))
                        revision = ReadRevision(temporaryFile);
                    Publish(temporaryPath, fullPath, expectedRevision);
                    return revision;
                }
                finally
                {
                    if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
                }
            }
        }

        private static void Publish(string temporaryPath, string fullPath, string expectedRevision)
        {
            string lockName;
            using (var hash = SHA256.Create())
                lockName = "WpfDemo.StProject." + BitConverter.ToString(
                    hash.ComputeHash(Utf8.GetBytes(fullPath.ToUpperInvariant())));

            using (var mutex = new Mutex(false, lockName))
            {
                try
                {
                    if (!mutex.WaitOne(0)) throw new IOException("다른 편집기가 프로젝트를 저장 중입니다. 다시 시도해 주세요.");
                }
                catch (AbandonedMutexException)
                {
                    // The lock is now held. The previous writer publishes the package in one file operation.
                }

                try
                {
                    var exists = File.Exists(fullPath);
                    if (expectedRevision != null)
                    {
                        if (!exists) throw RevisionConflict();
                        using (var current = File.OpenRead(fullPath))
                        {
                            if (ReadRevision(current) != expectedRevision) throw RevisionConflict();
                        }
                    }

                    if (exists) File.Replace(temporaryPath, fullPath, null);
                    else File.Move(temporaryPath, fullPath);
                }
                finally { mutex.ReleaseMutex(); }
            }
        }

        private static IOException RevisionConflict() =>
            new IOException("프로젝트 파일이 바뀌었습니다. 현재 편집 내용은 다른 이름으로 저장할 수 있습니다.");

        private static string ReadRevision(FileStream file)
        {
            if (file.Length > MaxPackageBytes) throw new InvalidDataException("프로젝트 패키지가 너무 큽니다.");
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(file));
        }

        private static StProjectDocument ReadDocument(Func<string, Stream> open, string revision = null)
        {
            StProject project;
            using (var manifest = ReadEntry(open, ManifestName))
                project = (StProject)new DataContractJsonSerializer(typeof(StProject)).ReadObject(manifest);
            Validate(project);
            using (var source = ReadEntry(open, project.SourceFile))
            using (var reader = new StreamReader(source, Utf8, detectEncodingFromByteOrderMarks: false))
                return new StProjectDocument(project, reader.ReadToEnd().TrimStart('\uFEFF'), revision);
        }

        private static MemoryStream ReadEntry(Func<string, Stream> open, string name)
        {
            var bytes = new MemoryStream();
            try
            {
                using (var entry = open(name))
                {
                    var buffer = new byte[4096];
                    int count;
                    while ((count = entry.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (bytes.Length + count > MaxEntryBytes)
                            throw new InvalidDataException("프로젝트 파일 또는 소스가 너무 큽니다.");
                        bytes.Write(buffer, 0, count);
                    }
                }
                bytes.Position = 0;
                return bytes;
            }
            catch
            {
                bytes.Dispose();
                throw;
            }
        }

        private static void Validate(StProject project)
        {
            if (project == null || project.SchemaVersion != 1 || string.IsNullOrWhiteSpace(project.Name) ||
                project.SourceFile == null || !SourceName.IsMatch(project.SourceFile) ||
                project.Mappings == null || project.Mappings.Any(mapping => mapping == null) ||
                project.Cases == null || project.Cases.Any(test => test == null || string.IsNullOrWhiteSpace(test.Name)))
                throw new InvalidDataException("지원하는 프로젝트 형식이 아닙니다.");
        }
    }

    public sealed class StMappingIssue
    {
        internal StMappingIssue(string message, int row = -1, StSymbol declaration = null)
        {
            Message = message;
            Row = row;
            Declaration = declaration;
        }

        public string Message { get; }
        public int Row { get; }
        internal StSymbol Declaration { get; }
    }

    public sealed class StBindings
    {
        private readonly List<Binding> _bindings = new List<Binding>();
        private readonly StProgram _program;

        public StBindings(StProgram program, IReadOnlyList<StMapping> mappings)
        {
            _program = program;
            var issues = new List<StMappingIssue>();
            var seenSignals = new HashSet<string>(StringComparer.Ordinal);
            var seenSymbols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var row = 0; row < mappings.Count; row++)
            {
                var mapping = mappings[row];
                var signal = SimulatorSignals.All.FirstOrDefault(item => item.Id == mapping.SignalId);
                var symbol = program.Symbols.FirstOrDefault(item =>
                    string.Equals(item.Name, mapping.Symbol, StringComparison.OrdinalIgnoreCase));

                if (signal == null) issues.Add(new StMappingIssue("가상 신호를 찾을 수 없습니다. " + mapping.SignalId, row));
                else if (symbol == null) issues.Add(new StMappingIssue("연결된 ST 변수를 찾을 수 없습니다. " + mapping.Symbol, row));
                else if (signal.IsInput != symbol.IsInput)
                    issues.Add(new StMappingIssue("신호와 변수의 입출력 방향이 다릅니다. " + symbol.Name, row));
                else if (signal.IsBoolean != (symbol.Type == StType.Bool))
                    issues.Add(new StMappingIssue($"신호 {signal.TypeLabel}과 변수 {StCompiler.TypeLabel(symbol.Type)} 타입이 다릅니다.", row));
                else if (seenSignals.Contains(signal.Id) || seenSymbols.Contains(symbol.Name))
                    issues.Add(new StMappingIssue("한 신호 또는 변수에 매핑이 중복됩니다. " + symbol.Name, row));
                else
                {
                    seenSignals.Add(signal.Id);
                    seenSymbols.Add(symbol.Name);
                    _bindings.Add(new Binding(signal, symbol));
                }
            }

            foreach (var symbol in program.Symbols.Where(symbol => !seenSymbols.Contains(symbol.Name)))
                issues.Add(new StMappingIssue("가상 신호에 연결되지 않은 ST 변수입니다. " + symbol.Name, declaration: symbol));
            Issues = issues.AsReadOnly();
        }

        public IReadOnlyList<StMappingIssue> Issues { get; }

        public SignalValue[] Evaluate(SignalValue[] inputs)
        {
            if (Issues.Count > 0) throw new InvalidOperationException("신호 매핑을 먼저 확인해 주세요.");
            var variables = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var values = ReadValues(inputs);
            foreach (var binding in _bindings.Where(item => item.Signal.IsInput))
            {
                if (!values.TryGetValue(binding.Signal.Id, out var value) || !value.Matches(binding.Signal.IsBoolean))
                    throw new InvalidDataException("신호의 입력 값 또는 타입이 올바르지 않습니다. " + binding.Signal.Id);
                variables.Add(binding.Symbol.Name, value.ToNumber());
            }

            var outputs = _program.Evaluate(variables);
            return _bindings.Where(item => !item.Signal.IsInput)
                .Select(item => SignalValue.FromNumber(item.Signal, outputs[item.Symbol.Name])).ToArray();
        }

        public static bool MatchesExpected(SignalValue[] outputs, SignalValue[] expected)
        {
            var values = ReadValues(expected);
            if (values.Count != outputs.Length)
                throw new InvalidDataException("기대 출력의 개수가 연결된 출력과 다릅니다.");

            var matches = true;
            foreach (var output in outputs)
            {
                if (!values.TryGetValue(output.SignalId, out var value) || !value.Matches(output.Boolean.HasValue))
                    throw new InvalidDataException("기대 출력의 신호 또는 타입이 올바르지 않습니다. " + output.SignalId);
                matches &= value.ToNumber() == output.ToNumber();
            }
            return matches;
        }

        private static Dictionary<string, SignalValue> ReadValues(SignalValue[] values)
        {
            var result = new Dictionary<string, SignalValue>(StringComparer.Ordinal);
            if (values == null) throw new InvalidDataException("신호 값이 없습니다.");
            foreach (var value in values)
            {
                if (value == null || string.IsNullOrWhiteSpace(value.SignalId) || result.ContainsKey(value.SignalId))
                    throw new InvalidDataException("신호 값의 ID가 비어 있거나 중복됩니다.");
                result.Add(value.SignalId, value);
            }
            return result;
        }

        private sealed class Binding
        {
            public Binding(SimulatorSignal signal, StSymbol symbol)
            {
                Signal = signal;
                Symbol = symbol;
            }

            public SimulatorSignal Signal { get; }
            public StSymbol Symbol { get; }
        }
    }
}
