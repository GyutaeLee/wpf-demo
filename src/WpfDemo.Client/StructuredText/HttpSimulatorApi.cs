using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WpfDemo.StructuredText
{
    internal sealed class HttpSimulatorApi
    {
        private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        private readonly string _address;
        private readonly HttpClient _client;

        public HttpSimulatorApi(string address, HttpClient client = null)
        {
            _address = address.TrimEnd('/') + "/api/simulator/snapshot";
            _client = client ?? Client;
        }

        public async Task<SimulatorSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, _address))
            {
                request.Headers.Add("X-Request-ID", Guid.NewGuid().ToString("D"));
                using (var response = await _client.SendAsync(request, cancellationToken))
                {
                    response.EnsureSuccessStatusCode();
                    using (var body = await response.Content.ReadAsStreamAsync())
                    {
                        var snapshot = (SimulatorSnapshot)new DataContractJsonSerializer(typeof(SimulatorSnapshot)).ReadObject(body);
                        if (snapshot == null ||
                            !DateTime.TryParseExact(snapshot.CapturedAtUtc, "O", CultureInfo.InvariantCulture,
                                DateTimeStyles.RoundtripKind, out var capturedAt) ||
                            capturedAt.Kind != DateTimeKind.Utc || !HasExpectedInputs(snapshot.Inputs))
                            throw new InvalidDataException("스냅샷 형식이 올바르지 않습니다.");
                        return snapshot;
                    }
                }
            }
        }

        private static bool HasExpectedInputs(SignalValue[] inputs)
        {
            var expected = SimulatorSignals.All.Where(signal => signal.IsInput)
                .ToDictionary(signal => signal.Id, StringComparer.Ordinal);
            if (inputs == null || inputs.Length != expected.Count) return false;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            return inputs.All(input => input?.SignalId != null && seen.Add(input.SignalId) &&
                expected.TryGetValue(input.SignalId, out var signal) && input.Matches(signal.IsBoolean));
        }
    }
}
