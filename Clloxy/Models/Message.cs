using CommunityToolkit.Mvvm.ComponentModel;

namespace Clloxy.Models
{
    public enum MessageType
    {
        Text,
        VoiceNote,
        Image,
        Video,
        Document,
        Contact,
        Location,
        Sticker,
        Poll,
        Audio,
        DateSeparator
    }

    public enum MessageStatus
    {
        Sending,
        Sent,
        Delivered,
        Read,
        Failed
    }

    public class ChatMessage : ObservableObject
    {
        public string Id { get; set; } = string.Empty;
        public string ConversationId { get; set; } = string.Empty;
        public string GroupId { get; set; } = string.Empty;
        public string SenderId { get; set; } = string.Empty;
        public bool IsSentByMe { get; set; }
        public string DecryptedText { get; set; } = string.Empty;
        public MessageType Type { get; set; } = MessageType.Text;
        public MessageStatus Status { get; set; } = MessageStatus.Sending;
        public DateTime Timestamp { get; set; }
        public string? MediaId { get; set; }
        public string? MediaUrl { get; set; }
        public string? ThumbnailUrl { get; set; }
        public long? FileSizeBytes { get; set; }
        public string? FileName { get; set; }
        public int? VoiceNoteDurationSeconds { get; set; }
        public string? SenderName { get; set; }

        // Computed bubble visibility (not date separators)
        public bool ShowSentBubble => IsSentByMe && Type != MessageType.DateSeparator;
        public bool ShowReceivedBubble => !IsSentByMe && Type != MessageType.DateSeparator;

        // Reply / quote
        public string? ReplyToId { get; set; }
        public string? ReplyToPreview { get; set; }
        public string? ReplyToSender { get; set; }

        // Edit
        public DateTime? EditedAt { get; set; }
        public bool IsEdited => EditedAt.HasValue;

        // View once
        public bool IsViewOnce { get; set; }
        public bool IsViewOnceOpened { get; set; }

        // Starred
        public bool IsStarred { get; set; }

        // Expiry (disappearing messages)
        public DateTime? ExpiresAt { get; set; }

        // Location
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string? LocationLabel { get; set; }

        // Poll
        public string? PollId { get; set; }
        public string? PollQuestion { get; set; }
        public List<PollOption>? PollOptions { get; set; }

        // Link preview
        public LinkPreview? LinkPreview { get; set; }

        // Mentions (for group messages)
        public List<string>? Mentions { get; set; }

        // Forwarded
        public bool IsForwarded { get; set; }

        // Sticker
        public string? StickerUrl { get; set; }

        // Delete for everyone
        public bool IsDeletedForEveryone { get; set; }

        // On-device translation result
        private string? _translatedText;
        public string? TranslatedText
        {
            get => _translatedText;
            set => SetProperty(ref _translatedText, value);
        }

        // Transcription (voice note on-device STT)
        private string? _transcript;
        public string? Transcript
        {
            get => _transcript;
            set => SetProperty(ref _transcript, value);
        }
        public string? LocalMediaPath { get; set; }
    }

    public class PollOption
    {
        public string Id { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public int VoteCount { get; set; }
        public bool IsVotedByMe { get; set; }
    }

    public class LinkPreview
    {
        public string Url { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? ImageUrl { get; set; }
        public string? Domain { get; set; }
    }

    public class Conversation
    {
        public string Id { get; set; } = string.Empty;
        public string PeerId { get; set; } = string.Empty;
        public string PeerDisplayName { get; set; } = string.Empty;
        public string? PeerAvatarUrl { get; set; }
        public string? LastMessagePreview { get; set; }
        public DateTime? LastMessageAt { get; set; }
        public int UnreadCount { get; set; }
        public bool IsGroup { get; set; }
        public bool IsOnline { get; set; }

        // Conversation settings
        public bool IsPinned { get; set; }
        public bool IsArchived { get; set; }
        public bool IsMuted { get; set; }
        public DateTime? MutedUntil { get; set; }
        public int DisappearTimerSeconds { get; set; }
    }

    public class UserStatus
    {
        public string Id { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string? MediaUrl { get; set; }
        public string? Caption { get; set; }
        public string ContentType { get; set; } = "image";
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public int ViewCount { get; set; }
        public bool IsViewedByMe { get; set; }
    }

    public class CallLogEntry
    {
        public string Id { get; set; } = string.Empty;
        public string PeerId { get; set; } = string.Empty;
        public string PeerName { get; set; } = string.Empty;
        public string? PeerAvatarUrl { get; set; }
        public bool IsIncoming { get; set; }
        public bool IsVideo { get; set; }
        public bool IsMissed { get; set; }
        public DateTime StartedAt { get; set; }
        public int? DurationSeconds { get; set; }
    }

    public class GroupMember
    {
        public string UserId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string Role { get; set; } = "MEMBER";
        public bool IsAdmin => Role == "ADMIN";
        public string? Tag { get; set; }
    }

    public class StickerPack
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? ThumbnailUrl { get; set; }
        public List<StickerItem> Stickers { get; set; } = new();
    }

    public class StickerItem
    {
        public string Id { get; set; } = string.Empty;
        public string FileUrl { get; set; } = string.Empty;
        public string? Emoji { get; set; }
    }

    public class AppContact
    {
        public string UserId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public bool IsOnline { get; set; }
    }
}
