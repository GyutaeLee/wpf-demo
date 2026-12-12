using System;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using WpfDemo.StructuredText;

namespace WpfDemo.Monitoring
{
    internal sealed class SimulatorFeed
    {
        private readonly HttpSimulatorApi _api;

        public SimulatorFeed(HttpSimulatorApi api) => _api = api;

        public async Task ReadSessionAsync(Action<SimulatorSnapshot, bool> publish, CancellationToken cancellation)
        {
            var initial = await _api.GetSnapshotAsync(cancellation);
            cancellation.ThrowIfCancellationRequested();
            publish(initial, false);

            var endpoint = new UriBuilder(_api.GetBaseAddress()) { Scheme = "ws", Path = SimulatorSignals.StreamPath };
            using (var socket = new ClientWebSocket())
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                socket.Options.Proxy = null;
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.ConnectAsync(endpoint.Uri, timeout.Token);
                var buffer = new byte[16 * 1024];
                while (!cancellation.IsCancellationRequested)
                {
                    // Bound the whole message, including fragmented frames.
                    timeout.CancelAfter(TimeSpan.FromSeconds(5));
                    var snapshot = await ReceiveAsync(socket, buffer, timeout.Token);
                    timeout.Token.ThrowIfCancellationRequested();
                    publish(snapshot, true);
                }
            }
        }

        internal static async Task<SimulatorSnapshot> ReceiveAsync(WebSocket socket, byte[] buffer, CancellationToken token)
        {
            int offset = 0;
            while (true)
            {
                var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, offset, buffer.Length - offset), token)
                    .ConfigureAwait(false);
                if (part.MessageType == WebSocketMessageType.Close)
                    throw new IOException("서버가 실시간 연결을 종료했습니다.");
                if (part.MessageType != WebSocketMessageType.Text)
                    throw new InvalidDataException("텍스트 메시지가 필요합니다.");

                offset += part.Count;
                if (part.EndOfMessage)
                {
                    using (var body = new MemoryStream(buffer, 0, offset, false))
                        return HttpSimulatorApi.ReadSnapshot(body);
                }
                if (offset == buffer.Length)
                    throw new InvalidDataException("가상 입력의 크기 제한을 초과했습니다.");
            }
        }
    }
}
