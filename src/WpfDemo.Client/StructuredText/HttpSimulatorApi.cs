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
        private static readonly HttpClient Client = new HttpClient(
            new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        {
            Timeout = TimeSpan.FromSeconds(5),
            MaxResponseContentBufferSize = 16 * 1024
        };
        private readonly string _address;
        private readonly HttpClient _client;

        public HttpSimulatorApi(string address, HttpClient client = null)
        {
            _address = address;
            _client = client ?? Client;
        }

        internal Uri GetBaseAddress()
        {
            if (!Uri.TryCreate(_address, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttp ||
                !address.IsLoopback || address.UserInfo.Length != 0 || address.AbsolutePath != "/" ||
                address.Query.Length != 0 || address.Fragment.Length != 0)
                throw new InvalidDataException("가상 입력은 로컬 HTTP API 주소에서만 가져올 수 있습니다.");

            return address;
        }

        public async Task<SimulatorSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, new Uri(GetBaseAddress(), SimulatorSignals.SnapshotPath)))
            {
                request.Headers.Add("X-Request-ID", Guid.NewGuid().ToString("D"));
                using (var response = await _client.SendAsync(request, cancellationToken))
                {
                    response.EnsureSuccessStatusCode();
                    using (var body = await response.Content.ReadAsStreamAsync())
                    {
                        return ReadSnapshot(body);
                    }
                }
            }
        }

        internal static SimulatorSnapshot ReadSnapshot(Stream body)
        {
            var snapshot = (SimulatorSnapshot)new DataContractJsonSerializer(typeof(SimulatorSnapshot)).ReadObject(body);
            if (snapshot == null ||
                !DateTime.TryParseExact(snapshot.CapturedAtUtc, "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var capturedAt) ||
                capturedAt.Kind != DateTimeKind.Utc || !HasExpectedInputs(snapshot.Inputs))
                throw new InvalidDataException("스냅샷 형식이 올바르지 않습니다.");
            return snapshot;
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
