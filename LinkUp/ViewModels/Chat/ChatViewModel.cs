using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Database.Models;
using LinkUp.Database.Repositories;
using LinkUp.Models;
using LinkUp.Services;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    [QueryProperty(nameof(PeerId), "peerId")]
    [QueryProperty(nameof(PeerName), "peerName")]
    public partial class ChatViewModel : ObservableObject
    {
        private readonly MessagingService _messagingService;
        private readonly MessageRepository _messageRepo;
        private readonly AudioRecorderService _audioRecorder;
        private readonly IAuthService _authService;
        private readonly DeviceRegistrationService _deviceRegService;

        [ObservableProperty]
        public partial string PeerId { get; set; }

        [ObservableProperty]
        public partial string PeerName { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SendTextCommand))]
        public partial string MessageText { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<ChatMessage> Messages { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial bool IsRecording { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial bool IsPeerTyping { get; set; }

        private CancellationTokenSource? _typingDebounce;

        public ChatViewModel(
            MessagingService messagingService,
            MessageRepository messageRepo,
            AudioRecorderService audioRecorder,
            IAuthService authService,
            DeviceRegistrationService deviceRegService)
        {
            _messagingService = messagingService;
            _messageRepo = messageRepo;
            _audioRecorder = audioRecorder;
            _authService = authService;
            _deviceRegService = deviceRegService;

            PeerId = string.Empty;
            PeerName = string.Empty;
            MessageText = string.Empty;
            Messages = new ObservableCollection<ChatMessage>();

            _messagingService.MessageReceived += OnMessageReceived;
        }

        [RelayCommand]
        private async Task LoadMessagesAsync()
        {
            IsLoading = true;
            try
            {
                var bundle = await _deviceRegService.GetPreKeyBundleAsync(PeerId);
                var localMessages = await _messageRepo.GetByConversationAsync(PeerId);

                var chatMessages = localMessages
                    .OrderBy(m => m.Timestamp)
                    .Select(m => new ChatMessage
                    {
                        Id = m.Id,
                        ConversationId = m.ConversationId,
                        SenderId = m.SenderId,
                        IsSentByMe = m.IsSentByMe,
                        DecryptedText = "[encrypted]",
                        Type = m.Type == "voice_note" ? MessageType.VoiceNote : MessageType.Text,
                        Status = Enum.TryParse<MessageStatus>(m.Status, true, out var s) ? s : MessageStatus.Sent,
                        Timestamp = m.Timestamp,
                        MediaId = m.MediaId,
                        VoiceNoteDurationSeconds = m.VoiceNoteDurationSeconds,
                    });

                Messages = new ObservableCollection<ChatMessage>(chatMessages);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private bool CanSendText => !IsLoading && !string.IsNullOrWhiteSpace(MessageText);

        [RelayCommand(CanExecute = nameof(CanSendText))]
        private async Task SendTextAsync()
        {
            var text = MessageText.Trim();
            if (string.IsNullOrEmpty(text)) return;

            MessageText = string.Empty;
            ErrorMessage = null;

            try
            {
                var bundle = await _deviceRegService.GetPreKeyBundleAsync(PeerId);
                var recipientDeviceId = bundle?.DeviceId ?? PeerId;
                var message = await _messagingService.SendTextAsync(PeerId, recipientDeviceId, text);
                Messages.Add(message);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Send failed: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task StartVoiceRecordingAsync()
        {
            try
            {
                await _audioRecorder.StartRecordingAsync();
                IsRecording = true;
            }
            catch (UnauthorizedAccessException)
            {
                ErrorMessage = "Microphone permission required";
            }
        }

        [RelayCommand]
        private async Task StopVoiceRecordingAsync()
        {
            if (!IsRecording) return;
            IsRecording = false;

            try
            {
                var (audioBytes, duration) = await _audioRecorder.StopRecordingAsync();
                ErrorMessage = $"Voice note recorded ({duration}s) — upload not yet implemented";
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Recording failed: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task StartCallAsync(bool video = false)
        {
            await Shell.Current.GoToAsync(video ? "VideoCall" : $"VoiceCall?peerId={PeerId}&peerName={Uri.EscapeDataString(PeerName)}");
        }

        private void OnMessageReceived(ChatMessage message)
        {
            if (message.ConversationId != PeerId) return;
            MainThread.BeginInvokeOnMainThread(() => Messages.Add(message));
        }
    }
}
