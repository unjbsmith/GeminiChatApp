using Newtonsoft.Json;
using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

public class GeminiLiveService
{
    private ClientWebSocket _webSocket;
    private readonly string _apiKey;
    private const string Url = "wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContent";

    public event Action<string> OnMessageReceived;
    public event Action<bool> OnStatusChanged;

    public GeminiLiveService()
    {
        try
        {
            _apiKey = Environment.GetEnvironmentVariable("Gemini API Key")
                      ?? throw new Exception("Environment variable 'Gemini API Key' not found.");
        }
        catch (Exception ex)
        {
            ShowError(ex, "Get Environment Variable");
        }
    }

    public async Task ConnectAsync()
    {
        if (_webSocket?.State == WebSocketState.Open) return;

        try
        {
            _webSocket = new ClientWebSocket();
            // Critical for NT8: Keep connection alive during long periods of price action
            _webSocket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

            var uri = new Uri($"{Url}?key={_apiKey}");

            // Added .ConfigureAwait(false) to prevent UI deadlocks in .NET 4.8
            await _webSocket.ConnectAsync(uri, CancellationToken.None).ConfigureAwait(false);

            OnStatusChanged?.Invoke(true);

            var setupMessage = new
            {
                setup = new
                {
                    model = "models/gemini-2.0-flash-exp",
                    generation_config = new { response_modalities = new[] { "TEXT" } }
                }
            };
            await SendJsonAsync(setupMessage).ConfigureAwait(false);

            _ = ListenLoop();
        }
        catch (Exception ex)
        {
            OnStatusChanged?.Invoke(false);
            ShowError(ex, "Connect Async");
        }
    }

    public async Task DisconnectAsync()
    {
        try
        {
            if (_webSocket != null && (_webSocket.State == WebSocketState.Open || _webSocket.State == WebSocketState.CloseReceived))
            {
                await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "User requested disconnect", CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Disconnect error: {ex.Message}");
        }
        finally
        {
            _webSocket?.Dispose();
            _webSocket = null;
            OnStatusChanged?.Invoke(false);
        }
    }

    public async Task SendTextAsync(string text)
    {
        if (_webSocket?.State != WebSocketState.Open)
        {
            System.Windows.MessageBox.Show("Please connect before sending a message.");
            return;
        }

        try
        {
            var message = new
            {
                client_content = new
                {
                    turns = new[] { new { role = "user", parts = new[] { new { text = text } } } },
                    turn_complete = true
                }
            };
            await SendJsonAsync(message).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ShowError(ex, "Send Text Async");
        }
    }

    private async Task SendJsonAsync(object obj)
    {
        var json = JsonConvert.SerializeObject(obj);
        var bytes = Encoding.UTF8.GetBytes(json);
        // Added .ConfigureAwait(false)
        await _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task ListenLoop()
    {
        var buffer = new byte[1024 * 16];
        try
        {
            while (_webSocket != null && _webSocket.State == WebSocketState.Open)
            {
                // Added .ConfigureAwait(false)
                var result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await DisconnectAsync().ConfigureAwait(false);
                    break;
                }

                var rawJson = Encoding.UTF8.GetString(buffer, 0, result.Count);
                dynamic response = JsonConvert.DeserializeObject(rawJson);
                string textOut = response?.serverContent?.modelTurn?.parts?[0]?.text;

                if (!string.IsNullOrEmpty(textOut))
                    OnMessageReceived?.Invoke(textOut);
            }
        }
        catch (Exception ex)
        {
            OnStatusChanged?.Invoke(false);
            ShowError(ex, "Listen Loop / Connection Lost");
        }
    }

    private void ShowError(Exception ex, string context)
    {
        // Use Application.Current.Dispatcher for WPF thread safety when showing dialogs from async tasks
        Application.Current.Dispatcher.Invoke(() =>
        {
            System.Windows.MessageBox.Show(
                $"{DateTime.Now}\nError in {context}:\n{ex.Message}",
                "Gemini Service Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        });
    }
}