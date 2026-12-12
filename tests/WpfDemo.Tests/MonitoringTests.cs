using Microsoft.VisualStudio.TestTools.UnitTesting;
using WpfDemo.Monitoring;
using WpfDemo.StructuredText;

namespace WpfDemo.Tests;

[TestClass]
public sealed class MonitoringTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static SimulatorSnapshot Sample(int second) => SimulatorSignals.Capture(Start.AddSeconds(second));

    private static void ApplySample(MonitorViewModel monitor, int second, bool fromStream = true) =>
        monitor.Apply(Sample(second), fromStream, Start.AddSeconds(second));

    private static StEditorViewModel Editor()
    {
        var editor = new StEditorViewModel(new HttpSimulatorApi("http://127.0.0.1:5187"));
        editor.Load(StProjectFile.OpenExample(Path.Combine(AppContext.BaseDirectory, "examples", "room-controller")), null);
        return editor;
    }

    private static MonitorViewModel Monitor()
    {
        var editor = Editor();
        editor.RunCasesCommand.Execute(null);
        return new MonitorViewModel(editor.ProjectName, editor.VerifiedBindings);
    }

    [TestMethod]
    public void EditingInvalidatesVerificationAndTheMonitorUsesTheTestedRule()
    {
        var editor = Editor();
        Assert.IsFalse(editor.CanMonitor);
        editor.RunCasesCommand.Execute(null);
        Assert.IsTrue(editor.CanMonitor);
        var standard = new MonitorViewModel(editor.ProjectName, editor.VerifiedBindings);
        editor.Source = editor.Source.Replace(">= 30", "> 30");
        editor.RunCasesCommand.Execute(null);
        Assert.IsFalse(editor.CanMonitor);
        editor.Source = editor.Source.Replace("> 30", "= 30");
        Assert.IsFalse(editor.CanMonitor);
        editor.RunCasesCommand.Execute(null);
        Assert.IsFalse(editor.CanMonitor);
        Assert.AreEqual("저장된 사례 · 3/4 통과", editor.EvaluationStatus);

        // Change the rule and its specification together, then verify which rule is running.
        var document = StProjectFile.OpenExample(Path.Combine(AppContext.BaseDirectory, "examples", "room-controller"));
        document.Project.Cases.Single(test => test.Name == "경계 초과").Expected.Single().Boolean = false;
        editor.Load(new StProjectDocument(document.Project, editor.Source), null);
        editor.RunCasesCommand.Execute(null);
        Assert.IsTrue(editor.CanMonitor);
        var changed = new MonitorViewModel(editor.ProjectName, editor.VerifiedBindings);
        ApplySample(standard, 10);
        ApplySample(changed, 10);
        Assert.IsTrue(standard.IsAlarm);
        Assert.IsFalse(changed.IsAlarm);
        editor.Mappings[0].Symbol = "Other";
        Assert.IsFalse(editor.CanMonitor);
    }

    [TestMethod]
    public void OnlyTransitionsGenerateAlarmEventsAndTheEnableSignalCanClearOne()
    {
        var monitor = Monitor();
        ApplySample(monitor, 0, false);
        Assert.IsFalse(monitor.IsLive);
        Assert.AreEqual("판정 보류", monitor.Alarm);
        ApplySample(monitor, 1);
        ApplySample(monitor, 5);
        ApplySample(monitor, 10);
        Assert.IsTrue(monitor.IsAlarm);
        Assert.AreEqual((short)31, monitor.Temperature);
        ApplySample(monitor, 15);
        Assert.AreEqual((short)31, monitor.Temperature);
        Assert.AreEqual("중지", monitor.InputState);
        Assert.IsFalse(monitor.IsAlarm);
        monitor.Filter = "알림";
        CollectionAssert.AreEqual(new[] { "알림 해제", "알림 발생", "초기 판정 · 정상" },
            monitor.Events.Select(item => item.Title).ToArray());
        monitor.Filter = "연결";
        Assert.AreEqual("수신 시작", monitor.Events.Single().Title);
    }

    [TestMethod]
    public void ReconnectStartsANewTrendWithoutInventingAnAlarmTransitionAcrossTheGap()
    {
        var monitor = Monitor();
        ApplySample(monitor, 10);
        monitor.Disconnected("통신 중단");
        monitor.Disconnected("통신 중단");
        Assert.IsFalse(monitor.IsLive);
        Assert.IsFalse(monitor.IsAlarm);
        Assert.AreEqual("마지막 조회 온도", monitor.ReadingLabel);
        Assert.AreEqual((short)31, monitor.Temperature);
        ApplySample(monitor, 20, false);
        Assert.AreEqual("재연결 중", monitor.Connection);
        ApplySample(monitor, 21);
        Assert.IsTrue(monitor.IsLive);
        Assert.AreEqual(1, monitor.Temperatures.Count);
        Assert.AreEqual(1, monitor.Events.Count(e => e.Title == "통신 중단"));
        Assert.AreEqual("초기 판정 · 정상", monitor.Events.First().Title);
        Assert.IsTrue(monitor.Events.Any(e => e.Title == "재연결 완료"));
        Assert.IsFalse(monitor.Events.Any(e => e.Title == "알림 해제"));
    }

    [TestMethod]
    public void StaleFutureAndOutOfScaleSamplesCannotReplaceTheLastReading()
    {
        var monitor = Monitor();
        ApplySample(monitor, 1);
        Assert.ThrowsExactly<InvalidDataException>(() => monitor.Apply(Sample(5), true, Start.AddSeconds(11)));
        Assert.ThrowsExactly<InvalidDataException>(() => monitor.Apply(Sample(9), true, Start.AddSeconds(3)));
        var bad = Sample(5);
        bad.Inputs[0].Integer = short.MaxValue;
        Assert.ThrowsExactly<InvalidDataException>(() => monitor.Apply(bad, true, Start.AddSeconds(5)));
        Assert.AreEqual((short)29, monitor.Temperature);
        Assert.AreEqual(1, monitor.Temperatures.Count);
        monitor.Disconnected("수신 데이터 오류");
        Assert.AreEqual(0, monitor.Temperatures.Count);
        Assert.ThrowsExactly<InvalidDataException>(() => ApplySample(monitor, 0, false));
        Assert.AreEqual("판정 보류", monitor.Alarm);
    }

    [TestMethod]
    public void BoundedDisplayRejectsRepeatedOrOlderFrames()
    {
        var monitor = Monitor();
        for (int second = 0; second < 1200; second++) ApplySample(monitor, second);
        Assert.AreEqual(30, monitor.Temperatures.Count);
        Assert.AreEqual(100, monitor.Events.Count());
        Assert.ThrowsExactly<InvalidDataException>(() => ApplySample(monitor, 1199));
        Assert.ThrowsExactly<InvalidDataException>(() => ApplySample(monitor, 0));
        Assert.AreEqual((short)31, monitor.Temperature);
    }
}
