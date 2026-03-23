using Clloxy.Models;

namespace Clloxy.Services
{
    public class InAppNotificationService
    {
        private readonly MessagingService _messaging;

        public event Action<InAppNotification>? NotificationReceived;

        private string? _activeChatPeerId;

        public InAppNotificationService(MessagingService messaging)
        {
            _messaging = messaging;
            _messaging.MessageReceived += OnMessageReceived;
        }

        public void SetActiveChat(string? peerId)
        {
            _activeChatPeerId = peerId;
        }

        private void OnMessageReceived(ChatMessage message)
        {
            if (message.IsSentByMe) return;
            if (message.ConversationId == _activeChatPeerId) return;

            var preview = message.Type switch
            {
                MessageType.Image => "📷 Photo",
                MessageType.Video => "📹 Video",
                MessageType.VoiceNote => "🎤 Voice message",
                MessageType.Document => "📄 Document",
                MessageType.Sticker => "🎭 Sticker",
                MessageType.Location => "📍 Location",
                _ => string.IsNullOrEmpty(message.DecryptedText) ? "New message" : message.DecryptedText
            };

            var notification = new InAppNotification
            {
                SenderId = message.SenderId,
                SenderName = message.SenderName ?? "Unknown",
                Preview = preview,
                ConversationId = message.ConversationId,
                Timestamp = DateTime.UtcNow
            };

            MainThread.BeginInvokeOnMainThread(() => NotificationReceived?.Invoke(notification));
        }
    }

    public class InAppNotification
    {
        public string SenderId { get; set; } = string.Empty;
        public string SenderName { get; set; } = string.Empty;
        public string Preview { get; set; } = string.Empty;
        public string ConversationId { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }
}
