using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using WpfDemo.StructuredText;

namespace WpfDemo.Monitoring
{
    internal sealed class MonitorViewModel : INotifyPropertyChanged
    {
        public const int TrendCapacity = 30;
        private readonly StBindings _bindings;
        private readonly List<MonitorEvent> _events = new List<MonitorEvent>();
        private readonly List<short> _temperatures = new List<short>();
        private bool _hasConnected;
        private bool _retrying;
        private string _filter = "전체";
        private DateTimeOffset? _captured;
        private bool? _warning;

        public MonitorViewModel(string project, StBindings bindings)
        {
            Project = project;
            _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public string Project { get; }
        public bool IsLive { get; private set; }
        public string Connection => IsLive ? "실시간 수신" : _retrying ? "재연결 중" : "연결 중";
        public string ReadingLabel => IsLive ? "실내 온도" : Temperature.HasValue ? "마지막 조회 온도" : "수신 대기";
        public string LastSample => _captured?.ToLocalTime().ToString("HH:mm:ss") ?? "—";
        public short? Temperature { get; private set; }
        public bool? Enabled { get; private set; }
        public string InputState => !IsLive ? "확인 대기" : Enabled == true ? "사용" : "중지";
        public bool IsAlarm => IsLive && _warning == true;
        public string Alarm => !IsLive ? "판정 보류" : IsAlarm ? "알림 발생" : "정상";
        public IReadOnlyList<short> Temperatures => _temperatures;
        public string[] Filters { get; } = { "전체", "연결", "알림" };
        public string Filter
        {
            get => _filter;
            set
            {
                if (value == null || value == _filter) return;
                _filter = value;
                Changed(nameof(Filter));
                Changed(nameof(Events));
            }
        }
        public IEnumerable<MonitorEvent> Events => _events.Where(item => Filter == "전체" || item.Category == Filter);

        // The window starts this loop on its dispatcher. Awaiting one read at a time preserves order.
        public async Task RunAsync(SimulatorFeed feed, CancellationToken cancellation)
        {
            while (!cancellation.IsCancellationRequested)
            {
                try
                {
                    await feed.ReadSessionAsync((sample, stream) => Apply(sample, stream, DateTimeOffset.UtcNow), cancellation);
                }
                catch (Exception error) when (error is HttpRequestException || error is WebException ||
                    error is WebSocketException || error is IOException || error is OperationCanceledException ||
                    error is InvalidDataException || error is SerializationException || error is System.Xml.XmlException)
                {
                    if (cancellation.IsCancellationRequested) return;
                    Disconnected(error is InvalidDataException || error is SerializationException || error is System.Xml.XmlException
                        ? "수신 데이터 오류" : "통신 중단");
                    await Task.Delay(TimeSpan.FromSeconds(2), cancellation);
                }
            }
        }

        internal void Apply(SimulatorSnapshot sample, bool fromStream, DateTimeOffset receivedAt)
        {
            var captured = DateTimeOffset.Parse(sample.CapturedAtUtc, CultureInfo.InvariantCulture);
            // Both processes run on the same PC. Even an ordered backlog can be stale.
            if ((receivedAt - captured).Duration() > TimeSpan.FromSeconds(5))
                throw new InvalidDataException("수집 시각이 현재 시각과 맞지 않습니다.");
            if (captured < _captured || (IsLive && captured == _captured))
                throw new InvalidDataException("수신 시각이 갱신되지 않았습니다.");

            var temperature = sample.Inputs.Single(input => input.SignalId == "room.temperature").Integer.Value;
            if (temperature < 29 || temperature > 31)
                throw new InvalidDataException("가상 온도 범위를 벗어났습니다.");
            var enabled = sample.Inputs.Single(input => input.SignalId == "room.enabled").Boolean.Value;
            _captured = captured;
            Temperature = temperature;
            Enabled = enabled;
            if (fromStream)
            {
                bool warning = _bindings.Evaluate(sample.Inputs).Single(output => output.SignalId == "room.warning").Boolean.Value;
                if (!IsLive)
                {
                    AddEvent(captured, "연결", _hasConnected ? "재연결 완료" : "수신 시작",
                        "HTTP 동기화 후 WebSocket 수신");
                    _hasConnected = true;
                }
                if (_warning != warning)
                {
                    var label = IsLive ? (warning ? "알림 발생" : "알림 해제") : (warning ? "초기 판정 · 알림" : "초기 판정 · 정상");
                    AddEvent(captured, "알림", label, $"{temperature} °C  ·  온도 확인 {(enabled ? "사용" : "중지")}");
                }
                _warning = warning;
                IsLive = true;
                _retrying = false;
                _temperatures.Add(temperature);
                if (_temperatures.Count > TrendCapacity) _temperatures.RemoveAt(0);
                Changed(nameof(Temperatures));
            }
            NotifyReading();
        }

        internal void Disconnected(string reason)
        {
            if (_retrying) return;
            _retrying = true;
            IsLive = false;
            _warning = null;
            _temperatures.Clear();
            Changed(nameof(Temperatures));
            AddEvent(DateTimeOffset.UtcNow, "연결", reason, "판정 보류 · 2초 후 재시도");
            NotifyReading();
        }

        private void AddEvent(DateTimeOffset time, string category, string title, string detail)
        {
            _events.Insert(0, new MonitorEvent(time, category, title, detail));
            if (_events.Count > 100) _events.RemoveAt(_events.Count - 1);
            Changed(nameof(Events));
        }

        private void NotifyReading()
        {
            Changed(nameof(IsLive));
            Changed(nameof(Connection));
            Changed(nameof(ReadingLabel));
            Changed(nameof(LastSample));
            Changed(nameof(Temperature));
            Changed(nameof(InputState));
            Changed(nameof(IsAlarm));
            Changed(nameof(Alarm));
        }

        private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    internal sealed class MonitorEvent
    {
        public MonitorEvent(DateTimeOffset time, string category, string title, string detail)
        {
            Time = time.ToLocalTime().ToString("HH:mm:ss");
            Category = category;
            Title = title;
            Detail = detail;
        }

        public string Time { get; }
        public string Category { get; }
        public string Title { get; }
        public string Detail { get; }
    }
}
