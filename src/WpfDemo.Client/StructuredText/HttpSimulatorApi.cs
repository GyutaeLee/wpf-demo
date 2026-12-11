using System;
using System.IO;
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
                        if (snapshot == null || snapshot.Inputs == null ||
                            !DateTimeOffset.TryParse(snapshot.CapturedAtUtc,
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.AdjustToUniversal, out _))
                            throw new InvalidDataException("스냅샷 형식이 올바르지 않습니다.");
                        return snapshot;
                    }
                }
            }
        }
    }
}
