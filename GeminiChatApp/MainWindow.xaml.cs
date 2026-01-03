using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GeminiChat
{
    public partial class MainWindow : Window
    {
        private GeminiLiveService _geminiService;
        private DateTime connectedAtTime;
        private TimeSpan duration;

        public MainWindow()
        {
            InitializeComponent();
            _geminiService = new GeminiLiveService();

            // Handle incoming messages and status updates
            _geminiService.OnMessageReceived += (msg) =>
            {
                Dispatcher.Invoke(() => ChatHistory.AppendText($"Gemini: {msg}\n"));
            };

            // Custom event for connection state changes (see service class below)
            _geminiService.OnStatusChanged += (isConnected) =>
            {
                Dispatcher.Invoke(() => UpdateUIStatus(isConnected));
            };
        }

        private void UpdateUIStatus(bool isConnected)
        {
            if (isConnected)
            {
                StatusCircle.Fill = Brushes.LimeGreen;
                StatusText.Text = $"Connected {DateTime.Now}";
                BtnConnect.Content = "Disconnect";
                BtnSubmit.IsEnabled = true;
                connectedAtTime = DateTime.Now;
            }
            else
            {
                duration = DateTime.Now - connectedAtTime;
                StatusCircle.Fill = Brushes.Red;
                StatusText.Text = $"Disconnected {DateTime.Now} ({duration})";
                BtnConnect.Content = "Connect";
                BtnSubmit.IsEnabled = false;
            }
        }

        private async void OnConnectClick(object sender, RoutedEventArgs e)
        {
            if (BtnConnect.Content.ToString() == "Connect")
            {
                StatusText.Text = "Connecting...";
                StatusCircle.Fill = Brushes.Orange;
                await _geminiService.ConnectAsync();
            }
            else
            {
                await _geminiService.DisconnectAsync();
            }
        }

        private async void OnSubmitClick(object sender, RoutedEventArgs e)
        {
            string text = UserInput.Text;
            if (string.IsNullOrWhiteSpace(text)) return;

            ChatHistory.AppendText($"You: {text}\n");
            UserInput.Clear();
            await _geminiService.SendTextAsync(text);
        }

        private void UserInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
            {
                e.Handled = true;
                if (BtnSubmit.IsEnabled) OnSubmitClick(sender, null);
            }
        }
    }
}