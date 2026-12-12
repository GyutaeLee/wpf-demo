using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace WpfDemo.StructuredText
{
    [DataContract]
    public sealed class SignalValue
    {
        [DataMember(Name = "signalId", IsRequired = true)] public string SignalId { get; set; }
        [DataMember(Name = "integer", EmitDefaultValue = false)] public short? Integer { get; set; }
        [DataMember(Name = "boolean", EmitDefaultValue = false)] public bool? Boolean { get; set; }

        public bool Matches(bool isBoolean) => isBoolean
            ? Boolean.HasValue && !Integer.HasValue
            : Integer.HasValue && !Boolean.HasValue;

        public int ToNumber() => Integer.HasValue ? Integer.Value : Boolean == true ? 1 : 0;

        public string DisplayValue() => Integer.HasValue
            ? Integer.Value.ToString(CultureInfo.InvariantCulture)
            : Boolean.HasValue ? (Boolean.Value ? "TRUE" : "FALSE") : "—";

        public static SignalValue FromNumber(SimulatorSignal signal, int value) => signal.IsBoolean
            ? new SignalValue { SignalId = signal.Id, Boolean = value != 0 }
            : new SignalValue { SignalId = signal.Id, Integer = checked((short)value) };
    }

    [DataContract]
    public sealed class SimulatorSnapshot
    {
        [DataMember(Name = "capturedAtUtc", IsRequired = true)] public string CapturedAtUtc { get; set; }
        [DataMember(Name = "inputs", IsRequired = true)] public SignalValue[] Inputs { get; set; }
    }

    public sealed class SimulatorSignal
    {
        internal SimulatorSignal(string id, string name, bool isBoolean, bool isInput)
        {
            Id = id;
            Name = name;
            IsBoolean = isBoolean;
            IsInput = isInput;
        }

        public string Id { get; }
        public string Name { get; }
        public bool IsBoolean { get; }
        public bool IsInput { get; }
        public string TypeLabel => IsBoolean ? "BOOL" : "INT";
        public string Direction => IsInput ? "입력" : "출력";
    }

    public static class SimulatorSignals
    {
        public const string SnapshotPath = "/api/simulator/snapshot";
        public const string StreamPath = "/api/simulator/stream";

        public static IReadOnlyList<SimulatorSignal> All { get; } = Array.AsReadOnly(new[]
        {
            new SimulatorSignal("room.temperature", "실내 온도 (°C)", isBoolean: false, isInput: true),
            new SimulatorSignal("room.enabled", "온도 확인 사용", isBoolean: true, isInput: true),
            new SimulatorSignal("room.warning", "온도 알림", isBoolean: true, isInput: false)
        });

        public static SimulatorSnapshot Capture(DateTime time)
        {
            var utc = time.ToUniversalTime();
            // Hold 31 °C for the last two phases so the effect of Enabled is observable.
            var phase = utc.Second / 5 % 4;
            var temperature = 29 + Math.Min(phase, 2);
            return new SimulatorSnapshot
            {
                CapturedAtUtc = utc.ToString("O", CultureInfo.InvariantCulture),
                Inputs = new[]
                {
                    new SignalValue { SignalId = "room.temperature", Integer = (short)temperature },
                    new SignalValue { SignalId = "room.enabled", Boolean = phase != 3 }
                }
            };
        }
    }
}
