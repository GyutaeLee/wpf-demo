using System.Net;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WpfDemo.StructuredText;

namespace WpfDemo.Tests;

[TestClass]
public sealed class StructuredTextTests
{
    [TestMethod]
    public void SourceChangeChangesOnlyTheComputedBoundaryResult()
    {
        var document = Example();
        var original = Bind(document);
        CollectionAssert.AreEqual(new[] { false, true, true, false },
            document.Project.Cases.Select(test => original.Evaluate(test.Inputs).Single().Boolean.Value).ToArray());

        var changed = Bind(new StProjectDocument(document.Project, document.Source.Replace(">= 30", "> 30")));
        var boundary = document.Project.Cases[1];
        var output = changed.Evaluate(boundary.Inputs);
        Assert.AreEqual(false, output.Single().Boolean);
        Assert.AreEqual(true, boundary.Expected.Single().Boolean);
        Assert.IsFalse(StBindings.MatchesExpected(output, boundary.Expected));
        Assert.IsTrue(StBindings.MatchesExpected(original.Evaluate(boundary.Inputs), boundary.Expected));
    }

    [DataTestMethod]
    [DataRow("RoomTempC >= 30 = Enabled")]
    [DataRow("Enabled <> RoomTempC < 30")]
    public void OrderingComparisonsBindBeforeEquality(string expression)
    {
        var document = Example();
        var bindings = Bind(new StProjectDocument(document.Project,
            document.Source.Replace("Enabled AND (RoomTempC >= 30)", expression)));

        CollectionAssert.AreEqual(new[] { false, true, true, false },
            document.Project.Cases.Select(test => bindings.Evaluate(test.Inputs).Single().Boolean.Value).ToArray());
    }

    [DataTestMethod]
    [DataRow("THEN", "THNE", "구문", "THNE")]
    [DataRow("RoomTempC >=", "Missing >=", "참조", "Missing")]
    [DataRow("RoomTempC >=", "Enabled >=", "타입", ">=")]
    public void DiagnosticIdentifiesTheOffendingToken(string original, string replacement, string kind, string token)
    {
        var document = Example();
        var source = document.Source.Replace(original, replacement);
        var compilation = StCompiler.Compile(source);

        Assert.IsNull(compilation.Program);
        Assert.IsNotNull(compilation.Diagnostic);
        Assert.AreEqual(kind, compilation.Diagnostic.Kind);
        Assert.AreEqual(token, source.Substring(compilation.Diagnostic.Start, compilation.Diagnostic.Length));
        Assert.AreEqual(10, compilation.Diagnostic.Line);
    }

    [TestMethod]
    public void RemovingADeclarationBindingReportsTheBrokenRowAndCanBeRepaired()
    {
        var document = Example();
        var compilation = StCompiler.Compile(document.Source.Replace("RoomTempC", "NewTemperature"));
        Assert.IsNotNull(compilation.Program);
        var invalid = new StBindings(compilation.Program, document.Project.Mappings);
        Assert.AreEqual(0, invalid.Issues.First().Row);
        StringAssert.Contains(invalid.Issues.First().Message, "RoomTempC");

        document.Project.Mappings[0].Symbol = "NewTemperature";
        var repaired = new StBindings(compilation.Program, document.Project.Mappings);
        Assert.AreEqual(0, repaired.Issues.Count);
        Assert.IsTrue(StBindings.MatchesExpected(repaired.Evaluate(document.Project.Cases[1].Inputs),
            document.Project.Cases[1].Expected));
    }

    [TestMethod]
    public void ProjectPackageRestoresSourceBindingsAndCasesAfterReplacingTheSavedFile()
    {
        var directory = Directory.CreateTempSubdirectory("st-project-test-");
        var path = Path.Combine(directory.FullName, "example.stproj");
        try
        {
            var document = Example();
            StProjectFile.Save(path, document);
            document.Project.Mappings[0].Symbol = "NewTemperature";
            var changed = document.Source.Replace("RoomTempC", "NewTemperature").Replace(">= 30", "> 30");
            StProjectFile.Save(path, new StProjectDocument(document.Project, changed));

            var reopened = StProjectFile.Open(path);
            Assert.AreEqual(changed, reopened.Source);
            Assert.AreEqual(document.Project.SourceFile, reopened.Project.SourceFile);
            Assert.AreEqual("NewTemperature", reopened.Project.Mappings[0].Symbol);
            Assert.AreEqual("경계 도달", reopened.Project.Cases[1].Name);
            Assert.IsFalse(StBindings.MatchesExpected(Bind(reopened).Evaluate(reopened.Project.Cases[1].Inputs),
                reopened.Project.Cases[1].Expected));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory.FullName));
        }
        finally { directory.Delete(recursive: true); }
    }

    [TestMethod]
    public void StaleEditorKeepsItsDraftAndTheSavedProject()
    {
        var directory = Directory.CreateTempSubdirectory("st-project-conflict-");
        var path = Path.Combine(directory.FullName, "original.stproj");
        var copy = Path.Combine(directory.FullName, "copy.stproj");
        try
        {
            StProjectFile.Save(path, Example());
            var first = new StEditorViewModel(null);
            var second = new StEditorViewModel(null);
            first.Load(StProjectFile.Open(path), path);
            second.Load(StProjectFile.Open(path), path);

            first.Source = first.Source.Replace(">= 30", "> 30");
            first.Save(path);
            first.Source = first.Source.Replace("> 30", ">= 31");
            first.Save(path);
            second.Source = second.Source.Replace(">= 30", ">= 29");

            Assert.ThrowsExactly<IOException>(() => second.Save(path));
            Assert.IsTrue(second.IsDirty);
            StringAssert.Contains(second.Source, ">= 29");
            Assert.AreEqual(first.Source, StProjectFile.Open(path).Source);
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory.FullName));

            second.Save(copy);
            Assert.IsFalse(second.IsDirty);
            Assert.AreEqual(second.Source, StProjectFile.Open(copy).Source);
        }
        finally { directory.Delete(recursive: true); }
    }

    [TestMethod]
    public async Task ConcurrentSavesAgainstTheSameRevisionHaveOneWinner()
    {
        var directory = Directory.CreateTempSubdirectory("st-project-concurrent-");
        var path = Path.Combine(directory.FullName, "original.stproj");
        try
        {
            var baseline = Example();
            var revision = StProjectFile.Save(path, baseline);
            var first = baseline.Source.Replace(">= 30", ">= 31");
            var second = baseline.Source.Replace(">= 30", ">= 29");

            Task<bool> TrySave(string source) => Task.Run(() =>
            {
                try
                {
                    StProjectFile.Save(path, new StProjectDocument(baseline.Project, source), revision);
                    return true;
                }
                catch (IOException) { return false; }
            });

            var saved = await Task.WhenAll(TrySave(first), TrySave(second));
            Assert.AreEqual(1, saved.Count(won => won));
            Assert.AreEqual(saved[0] ? first : second, StProjectFile.Open(path).Source);
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory.FullName));
        }
        finally { directory.Delete(recursive: true); }
    }

    [DataTestMethod]
    [DataRow("http")]
    [DataRow("timestamp")]
    [DataRow("missing input")]
    [DataRow("duplicate signal")]
    [DataRow("wrong type")]
    public async Task SnapshotFailureKeepsLocalCasesAvailableAndRetryUsesTheSnapshotInput(string failure)
    {
        using var handler = new SnapshotHandler(failure);
        using var client = new HttpClient(handler);
        var model = new StEditorViewModel(new HttpSimulatorApi("http://127.0.0.1", client));
        var document = Example();
        model.Load(document, null);

        await model.FetchSnapshotAsync();
        StringAssert.Contains(model.SnapshotStatus, "다시 시도");
        Assert.IsFalse(model.RunSnapshotCommand.CanExecute(null));
        model.RunCasesCommand.Execute(null);
        Assert.AreEqual("저장된 사례 · 4/4 통과", model.EvaluationStatus);

        await model.FetchSnapshotAsync();
        Assert.IsTrue(model.RunSnapshotCommand.CanExecute(null));
        model.RunSnapshotCommand.Execute(null);
        Assert.AreEqual("가상 장비 스냅샷 · 평가 완료", model.EvaluationStatus);
        StringAssert.Contains(model.Results.Single().Actual, "TRUE");
        Assert.AreEqual("—", model.Results.Single().Expected);

        model.Source = document.Source.Replace("RoomTempC >=", "Enabled >=");
        Assert.AreEqual(0, model.Results.Count);
        Assert.IsFalse(model.RunCasesCommand.CanExecute(null));
        Assert.IsFalse(model.RunSnapshotCommand.CanExecute(null));
        model.Source = document.Source;
        Assert.IsTrue(model.RunCasesCommand.CanExecute(null));
    }

    [DataTestMethod]
    [DataRow("invalid-local-address")]
    [DataRow("http://example.invalid:5187")]
    [DataRow("https://127.0.0.1:5187")]
    [DataRow("http://user@localhost:5187")]
    [DataRow("http://localhost:5187/demo")]
    [DataRow("http://localhost:5187?profile=demo")]
    [DataRow("http://localhost:5187#demo")]
    public async Task SnapshotRequiresALoopbackHttpBaseAddress(string address)
    {
        using var handler = new SnapshotHandler(null);
        using var client = new HttpClient(handler);
        var api = new HttpSimulatorApi(address, client);

        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => api.GetSnapshotAsync(CancellationToken.None));
        Assert.AreEqual(0, handler.RequestCount);
    }

    [TestMethod]
    public async Task RefreshingTheSnapshotClearsItsResultAndKeepsStoredCaseResults()
    {
        using var handler = new SnapshotHandler(null);
        using var client = new HttpClient(handler);
        var model = new StEditorViewModel(new HttpSimulatorApi("http://127.0.0.1:5187", client));
        model.Load(Example(), null);
        await model.FetchSnapshotAsync();
        model.RunSnapshotCommand.Execute(null);
        Assert.AreEqual(1, model.Results.Count);

        await model.FetchSnapshotAsync();
        Assert.AreEqual(0, model.Results.Count);
        Assert.AreEqual("검사 통과 · 미평가", model.EvaluationStatus);

        model.RunCasesCommand.Execute(null);
        await model.FetchSnapshotAsync();
        Assert.AreEqual(4, model.Results.Count);
        Assert.AreEqual("저장된 사례 · 4/4 통과", model.EvaluationStatus);
    }

    private static StProjectDocument Example() => StProjectFile.OpenExample(
        Path.Combine(AppContext.BaseDirectory, "examples", "room-controller"));

    private static StBindings Bind(StProjectDocument document)
    {
        var compiled = StCompiler.Compile(document.Source);
        Assert.IsNull(compiled.Diagnostic, compiled.Diagnostic?.Message);
        var bindings = new StBindings(compiled.Program, document.Project.Mappings);
        Assert.AreEqual(0, bindings.Issues.Count);
        return bindings;
    }

    private sealed class SnapshotHandler : HttpMessageHandler
    {
        private const string Temperature = """{"signalId":"room.temperature","integer":30,"boolean":null}""";
        private const string Enabled = """{"signalId":"room.enabled","integer":null,"boolean":true}""";
        private readonly string _failure;
        private int _requests;

        public SnapshotHandler(string failure) => _failure = failure;
        public int RequestCount => _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual("/api/simulator/snapshot", request.RequestUri.AbsolutePath);
            var failure = ++_requests == 1 ? _failure : null;
            if (failure == "http") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

            var timestamp = failure == "timestamp" ? "16:05:00" : "2026-12-11T00:00:05.0000000Z";
            var inputs = failure switch
            {
                "missing input" => Temperature,
                "duplicate signal" => Temperature + "," + Temperature,
                "wrong type" => Temperature + "," + """{"signalId":"room.enabled","integer":1}""",
                _ => Temperature + "," + Enabled
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"capturedAtUtc":"{{timestamp}}","inputs":[{{inputs}}]}""",
                    Encoding.UTF8, "application/json")
            });
        }
    }
}
