using System.Net.WebSockets;
using System.Text.Json;
using WpfDemo.StructuredText;

namespace WpfDemo.Api;

internal static class SimulatorStream
{
    public static async Task SendAsync(HttpContext context)
    {
        // The desktop client doesn't send Origin. Reject cross-origin browser subscriptions.
        if (context.Request.Headers.ContainsKey("Origin"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        var token = lifetime.Token;
        // A subscriber can close the stream but never sends commands.
        var incoming = socket.ReceiveAsync(new ArraySegment<byte>(new byte[1]), token);
        try
        {
            while (!incoming.IsCompleted)
            {
                var sample = SimulatorSignals.Capture(DateTime.UtcNow);
                var json = JsonSerializer.SerializeToUtf8Bytes(sample, JsonSerializerOptions.Web);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.SendAsync(json.AsMemory(), WebSocketMessageType.Text, true, timeout.Token);
                await Task.WhenAny(incoming, Task.Delay(TimeSpan.FromSeconds(1), token));
                token.ThrowIfCancellationRequested();
            }

            var message = await incoming;
            var status = message.MessageType == WebSocketMessageType.Close
                ? WebSocketCloseStatus.NormalClosure : WebSocketCloseStatus.PolicyViolation;
            await socket.CloseOutputAsync(status, "", token);
        }
        catch (Exception error) when (error is OperationCanceledException or WebSocketException)
        {
            socket.Abort();
        }
        finally
        {
            lifetime.Cancel();
            await ((Task)incoming).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}
