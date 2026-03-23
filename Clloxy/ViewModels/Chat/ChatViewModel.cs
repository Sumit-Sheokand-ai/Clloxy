using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Database.Models;
using Clloxy.Database.Repositories;
using Clloxy.Models;
using Clloxy.Pages.Main;
using Clloxy.Services;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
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
        private readonly IApiClient _apiClient;
        private readonly MediaEncryptionService _mediaEncryption;
        private readonly ITranscriptionService _transcriptionService;
        private readonly ITranslationService _translationService;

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

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(InputPlaceholder))]
        public partial ChatMessage? ReplyToMessage { get; set; }

        [ObservableProperty]
        public partial ChatMessage? EditingMessage { get; set; }

        private CancellationTokenSource? _typingDebounce;

        public string InputPlaceholder => EditingMessage != null ? "Edit message..." : "Message";

        // Multi-select mode
        [ObservableProperty]
        public partial bool IsSelectionMode { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<ChatMessage> SelectedMessages { get; set; } = new();

        public ChatViewModel(
            MessagingService messagingService,
            MessageRepository messageRepo,
            AudioRecorderService audioRecorder,
            IAuthService authService,
            DeviceRegistrationService deviceRegService,
            IApiClient apiClient,
            MediaEncryptionService mediaEncryption,
            ITranscriptionService transcriptionService,
            ITranslationService translationService)
        {
            _messagingService = messagingService;
            _messageRepo = messageRepo;
            _audioRecorder = audioRecorder;
            _authService = authService;
            _deviceRegService = deviceRegService;
            _apiClient = apiClient;
            _mediaEncryption = mediaEncryption;
            _transcriptionService = transcriptionService;
            _translationService = translationService;

            PeerId = string.Empty;
            PeerName = string.Empty;
            MessageText = string.Empty;
            Messages = new ObservableCollection<ChatMessage>();

            _messagingService.MessageReceived += OnMessageReceived;
            _messagingService.MessageDeletedForEveryone += OnMessageDeletedForEveryone;
        }

        [RelayCommand]
        private async Task LoadMessagesAsync()
        {
            IsLoading = true;
            try
            {
                // Load from local DB first
                var localMessages = await _messageRepo.GetByConversationAsync(PeerId);
                var rawMessages = localMessages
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
                Messages = new ObservableCollection<ChatMessage>(InjectDateSeparators(rawMessages));

                // Then fetch from server if local is empty
                if (!Messages.Any())
                {
                    await FetchHistoryAsync();
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task FetchHistoryAsync()
        {
            try
            {
                var response = await _apiClient.GetDataAsync<MessageHistoryResponse>(
                    $"/api/messages/history?peerId={PeerId}&limit=50");
                if (response?.Messages != null)
                {
                    var msgs = response.Messages
                        .OrderBy(m => m.ServerTimestamp)
                        .Select(m => new ChatMessage
                        {
                            Id = m.MessageId,
                            ConversationId = PeerId,
                            SenderId = m.SenderId,
                            IsSentByMe = m.SenderId != PeerId,
                            DecryptedText = "[Encrypted]",
                            Timestamp = m.ServerTimestamp,
                        });
                    Messages = new ObservableCollection<ChatMessage>(InjectDateSeparators(msgs));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Chat] History fetch error: {ex.Message}");
            }
        }

        private bool CanSendText => !IsLoading && !string.IsNullOrWhiteSpace(MessageText);

        [RelayCommand(CanExecute = nameof(CanSendText))]
        private async Task SendTextAsync()
        {
            var text = MessageText.Trim();
            if (string.IsNullOrEmpty(text)) return;

            // Handle edit
            if (EditingMessage != null)
            {
                await SendEditAsync(text);
                return;
            }

            MessageText = string.Empty;
            ErrorMessage = null;

            try
            {
                var bundle = await _deviceRegService.GetPreKeyBundleAsync(PeerId);
                var recipientDeviceId = bundle?.DeviceId ?? PeerId;
                var message = await _messagingService.SendTextAsync(PeerId, recipientDeviceId, text,
                    replyToId: ReplyToMessage?.Id,
                    replyToPreview: ReplyToMessage?.DecryptedText,
                    replyToSender: ReplyToMessage?.SenderName);

                if (message != null)
                {
                    message.ReplyToId = ReplyToMessage?.Id;
                    message.ReplyToPreview = ReplyToMessage?.DecryptedText;
                    message.ReplyToSender = ReplyToMessage?.SenderName;
                    Messages.Add(message);
                }
                ReplyToMessage = null;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Send failed: {ex.Message}";
            }
        }

        private async Task SendEditAsync(string newText)
        {
            var editing = EditingMessage!;
            EditingMessage = null;
            MessageText = string.Empty;

            try
            {
                // In a real implementation, re-encrypt the new text and send via WebSocket message:edit
                // For now, update local state
                var existing = Messages.FirstOrDefault(m => m.Id == editing.Id);
                if (existing != null)
                {
                    existing.DecryptedText = newText;
                    existing.EditedAt = DateTime.UtcNow;
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Edit failed: {ex.Message}";
            }
        }

        [RelayCommand]
        private void SetReply(ChatMessage message)
        {
            ReplyToMessage = message;
        }

        [RelayCommand]
        private void CancelReply()
        {
            ReplyToMessage = null;
        }

        [RelayCommand]
        private void StartEdit(ChatMessage message)
        {
            if (!message.IsSentByMe) return;
            EditingMessage = message;
            MessageText = message.DecryptedText;
            ReplyToMessage = null;
        }

        [RelayCommand]
        private async Task OpenStickerPickerAsync()
        {
            await Shell.Current.GoToAsync("StickerPicker");
        }

        [RelayCommand]
        private async Task ScheduleMessageAsync()
        {
            if (string.IsNullOrWhiteSpace(MessageText)) return;
            var dateStr = await Shell.Current.CurrentPage.DisplayPromptAsync(
                "Schedule Message",
                "Enter date/time (yyyy-MM-dd HH:mm UTC):",
                initialValue: DateTime.UtcNow.AddHours(1).ToString("yyyy-MM-dd HH:mm"),
                maxLength: 20,
                keyboard: Keyboard.Default);
            if (dateStr == null) return;

            if (!DateTime.TryParseExact(dateStr, "yyyy-MM-dd HH:mm",
                null, System.Globalization.DateTimeStyles.AssumeUniversal, out var scheduledAt))
            {
                ErrorMessage = "Invalid date format";
                return;
            }

            if (scheduledAt - DateTime.UtcNow < TimeSpan.FromMinutes(2))
            {
                ErrorMessage = "Schedule time must be at least 2 minutes in the future";
                return;
            }

            try
            {
                await _apiClient.PostVoidAsync("/api/messages/schedule", new
                {
                    recipientId = PeerId,
                    ciphertext = System.Text.Encoding.UTF8.GetBytes(MessageText), // encrypted in production
                    scheduledAt = scheduledAt.ToString("o"),
                });
                MessageText = string.Empty;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Schedule failed: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task AttachAsync()
        {
            var action = await Shell.Current.CurrentPage.DisplayActionSheet(
                "Attach", "Cancel", null, "Photo", "Video", "Document", "Contact", "Sticker");

            if (action == null || action == "Cancel") return;

            try
            {
                if (action == "Photo")
                {
                    var result = await MediaPicker.Default.PickPhotoAsync();
                    if (result != null)
                        await SendMediaAsync(result.FullPath, MessageType.Image, result.FileName);
                }
                else if (action == "Video")
                {
                    var result = await MediaPicker.Default.PickVideoAsync();
                    if (result != null)
                        await SendMediaAsync(result.FullPath, MessageType.Video, result.FileName);
                }
                else if (action == "Document")
                {
                    var result = await FilePicker.Default.PickAsync();
                    if (result != null)
                        await SendMediaAsync(result.FullPath, MessageType.Document, result.FileName);
                }
                else if (action == "Contact")
                {
                    await SendContactAsync();
                }
                else if (action == "Sticker")
                {
                    await OpenStickerPickerAsync();
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Attach failed: {ex.Message}";
            }
        }

        private async Task SendContactAsync()
        {
            try
            {
                var contact = await Contacts.Default.PickContactAsync();
                if (contact == null) return;

                var phone = contact.Phones.FirstOrDefault()?.PhoneNumber ?? string.Empty;
                var vCard = $"BEGIN:VCARD\r\nVERSION:3.0\r\nFN:{contact.DisplayName}\r\nTEL:{phone}\r\nEND:VCARD";
                var vCardBytes = System.Text.Encoding.UTF8.GetBytes(vCard);

                // Encrypt and upload
                var tempPath = Path.Combine(FileSystem.CacheDirectory, $"contact_{Guid.NewGuid()}.vcf");
                await File.WriteAllBytesAsync(tempPath, vCardBytes);
                await SendMediaAsync(tempPath, MessageType.Contact, $"{contact.DisplayName}.vcf");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Contact send failed: {ex.Message}";
            }
        }

        private async Task SendMediaAsync(string filePath, MessageType type, string? fileName)
        {
            ErrorMessage = null;
            try
            {
                var mimeType = GetMimeType(type, fileName);
                var fileBytes = await File.ReadAllBytesAsync(filePath);

                // Encrypt media — mediaKey travels inside the E2EE Signal message, never to server
                var (encryptedBytes, mediaKey) = await _mediaEncryption.EncryptAsync(fileBytes);

                // Get presigned upload URL
                var uploadResp = await _apiClient.PostDataAsync<UploadUrlResponse>(
                    "/api/media/upload-url", new { mimeType });
                if (uploadResp?.UploadUrl == null) return;

                // PUT encrypted bytes to R2/S3 presigned URL
                using var http = new HttpClient();
                using var content = new ByteArrayContent(encryptedBytes);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mimeType);
                var putResponse = await http.PutAsync(uploadResp.UploadUrl, content);
                putResponse.EnsureSuccessStatusCode();

                // Signal message payload includes mediaId + mediaKey (only recipient can decrypt)
                var payload = System.Text.Json.JsonSerializer.Serialize(new
                {
                    type = type.ToString().ToLowerInvariant(),
                    mediaId = uploadResp.MediaId,
                    mediaKeyBase64 = Convert.ToBase64String(mediaKey),
                    fileName,
                });

                // Optimistic local message
                var message = new ChatMessage
                {
                    Id = Guid.NewGuid().ToString(),
                    ConversationId = PeerId,
                    IsSentByMe = true,
                    Type = type,
                    MediaId = uploadResp.MediaId,
                    FileName = fileName,
                    Timestamp = DateTime.UtcNow,
                    Status = MessageStatus.Sending,
                };
                Messages.Add(message);

                await _messagingService.SendTextAsync(PeerId, PeerId, payload);
                message.Status = MessageStatus.Sent;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Upload failed: {ex.Message}";
            }
        }

        private static string GetMimeType(MessageType type, string? fileName) => type switch
        {
            MessageType.Image => "image/jpeg",
            MessageType.Video => "video/mp4",
            _ => "application/octet-stream",
        };

        [RelayCommand]
        public async Task StarMessageAsync(ChatMessage message)
        {
            try
            {
                await _apiClient.PostAsync<object>($"/api/messages/{message.Id}/star", new { });
                message.IsStarred = true;
            }
            catch { }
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
                var (audioBytes, durationSeconds) = await _audioRecorder.StopRecordingAsync();
                if (audioBytes.Length == 0) return;

                // Encrypt audio — mediaKey stays inside Signal envelope
                var (encryptedBytes, mediaKey) = await _mediaEncryption.EncryptAsync(audioBytes);

                // Get presigned upload URL for audio
                var uploadResp = await _apiClient.PostDataAsync<UploadUrlResponse>(
                    "/api/media/upload-url", new { mimeType = "audio/m4a" });
                if (uploadResp?.UploadUrl == null) return;

                // PUT encrypted audio to R2
                using var http = new HttpClient();
                using var content = new ByteArrayContent(encryptedBytes);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/m4a");
                (await http.PutAsync(uploadResp.UploadUrl, content)).EnsureSuccessStatusCode();

                // Signal payload with mediaKey — only recipient can decrypt
                var payload = System.Text.Json.JsonSerializer.Serialize(new
                {
                    type = "voice_note",
                    mediaId = uploadResp.MediaId,
                    mediaKeyBase64 = Convert.ToBase64String(mediaKey),
                    durationSeconds,
                });

                var message = new ChatMessage
                {
                    Id = Guid.NewGuid().ToString(),
                    ConversationId = PeerId,
                    IsSentByMe = true,
                    Type = MessageType.VoiceNote,
                    MediaId = uploadResp.MediaId,
                    VoiceNoteDurationSeconds = durationSeconds,
                    Timestamp = DateTime.UtcNow,
                    Status = MessageStatus.Sending,
                };
                Messages.Add(message);

                await _messagingService.SendTextAsync(PeerId, PeerId, payload);
                message.Status = MessageStatus.Sent;
                ErrorMessage = null;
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

        [RelayCommand]
        private async Task OpenContactProfileAsync()
        {
            await Shell.Current.GoToAsync($"ContactProfile?peerId={PeerId}&peerName={Uri.EscapeDataString(PeerName)}");
        }

        private void OnMessageReceived(ChatMessage message)
        {
            if (message.ConversationId != PeerId) return;
            MainThread.BeginInvokeOnMainThread(() => Messages.Add(message));
        }

        private void OnMessageDeletedForEveryone(string messageId)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var message = Messages.FirstOrDefault(m => m.Id == messageId);
                if (message != null)
                    message.IsDeletedForEveryone = true;
            });
        }

        // ── Date Separators ──────────────────────────────────────────────────

        private static IEnumerable<ChatMessage> InjectDateSeparators(IEnumerable<ChatMessage> messages)
        {
            DateTime? lastDate = null;
            foreach (var msg in messages)
            {
                var date = msg.Timestamp.Date;
                if (lastDate == null || date != lastDate.Value)
                {
                    lastDate = date;
                    yield return new ChatMessage
                    {
                        Id = $"sep_{date:yyyyMMdd}",
                        Type = MessageType.DateSeparator,
                        DecryptedText = FormatDateSeparator(date),
                        Timestamp = date,
                        IsSentByMe = false,
                    };
                }
                yield return msg;
            }
        }

        private static string FormatDateSeparator(DateTime date)
        {
            var today = DateTime.Today;
            if (date == today) return "Today";
            if (date == today.AddDays(-1)) return "Yesterday";
            return date.ToString("MMMM d, yyyy");
        }

        // ── Context Menu ─────────────────────────────────────────────────────

        [RelayCommand]
        private async Task ShowContextMenuAsync(ChatMessage message)
        {
            if (message.Type == MessageType.DateSeparator) return;

            var vm = new ContextMenuViewModel(message, this);
            var sheet = new ContextMenuSheet(vm);
            await Shell.Current.Navigation.PushModalAsync(sheet, animated: true);
        }

        [RelayCommand]
        private async Task CopyMessageAsync(ChatMessage message)
        {
            if (!string.IsNullOrEmpty(message.DecryptedText))
                await Clipboard.Default.SetTextAsync(message.DecryptedText);
        }

        [RelayCommand]
        private async Task ShowMessageInfoAsync(ChatMessage message)
        {
            await Shell.Current.GoToAsync("MessageInfo");
        }

        [RelayCommand]
        private async Task DeleteMessageAsync(ChatMessage message)
        {
            var choice = await Shell.Current.CurrentPage.DisplayActionSheet(
                "Delete message?", "Cancel", null,
                "Delete for me", message.IsSentByMe ? "Delete for everyone" : null);

            if (choice == null || choice == "Cancel") return;

            try
            {
                if (choice == "Delete for everyone")
                {
                    await _apiClient.DeleteVoidAsync($"/api/messages/{message.Id}?scope=all");
                    message.IsDeletedForEveryone = true;
                }
                else
                {
                    var idx = Messages.IndexOf(message);
                    if (idx >= 0)
                        Messages.RemoveAt(idx);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Delete failed: {ex.Message}";
            }
        }

        [RelayCommand]
        public async Task ForwardMessageAsync(ChatMessage message)
        {
            await Shell.Current.GoToAsync("ForwardPicker");
        }

        public async Task TranslateMessageAsync(ChatMessage message)
        {
            try
            {
                var translated = await _translationService.TranslateAsync(message.DecryptedText ?? string.Empty, "en");
                message.TranslatedText = translated ?? "Translation unavailable";
            }
            catch (Exception ex)
            {
                ErrorMessage = ex.Message;
                System.Diagnostics.Debug.WriteLine($"TranslateMessageAsync: {ex}");
            }
        }

        public async Task TranscribeMessageAsync(ChatMessage message)
        {
            if (string.IsNullOrEmpty(message.LocalMediaPath))
            {
                message.Transcript = "No audio file available";
                return;
            }
            try
            {
                var transcript = await _transcriptionService.TranscribeAudioAsync(message.LocalMediaPath);
                message.Transcript = transcript ?? "Transcript unavailable";
            }
            catch (Exception ex)
            {
                ErrorMessage = ex.Message;
                System.Diagnostics.Debug.WriteLine($"TranscribeMessageAsync: {ex}");
            }
        }

        public async Task DeleteForEveryoneAsync(ChatMessage message)
        {
            try
            {
                await _apiClient.DeleteVoidAsync($"/api/messages/{message.Id}?scope=all");
                message.IsDeletedForEveryone = true;
            }
            catch (Exception ex)
            {
                ErrorMessage = ex.Message;
            }
        }

        [RelayCommand]
        private void ToggleSelectionMode()
        {
            IsSelectionMode = !IsSelectionMode;
            if (!IsSelectionMode) SelectedMessages.Clear();
        }

        [RelayCommand]
        private void SelectMessage(ChatMessage message)
        {
            if (!IsSelectionMode) return;
            if (SelectedMessages.Contains(message))
                SelectedMessages.Remove(message);
            else
                SelectedMessages.Add(message);
        }

        [RelayCommand]
        private async Task DeleteSelectedAsync()
        {
            foreach (var m in SelectedMessages.ToList())
                await DeleteMessageAsync(m);
            SelectedMessages.Clear();
            IsSelectionMode = false;
        }

        [RelayCommand]
        private async Task OpenInChatSearchAsync()
        {
            await Shell.Current.GoToAsync($"InChatSearch?conversationId={PeerId}");
        }

        [RelayCommand]
        private async Task OpenSafetyNumberAsync()
        {
            await Shell.Current.GoToAsync(
                $"SafetyNumber?peerId={PeerId}&peerName={Uri.EscapeDataString(PeerName)}");
        }

        [RelayCommand]
        private async Task CaptureCameraPhotoAsync()
        {
            try
            {
                var result = await MediaPicker.Default.CapturePhotoAsync();
                if (result != null)
                    await SendMediaAsync(result.FullPath, MessageType.Image, result.FileName);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Camera failed: {ex.Message}";
            }
        }

        private class MessageHistoryResponse
        {
            public List<MessageDto> Messages { get; set; } = new();
            public string? NextCursor { get; set; }
        }

        private class MessageDto
        {
            public string MessageId { get; set; } = string.Empty;
            public string SenderId { get; set; } = string.Empty;
            public DateTime ServerTimestamp { get; set; }
        }

        private class UploadUrlResponse
        {
            public string? UploadUrl { get; set; }
            public string? MediaId { get; set; }
        }
    }
}
