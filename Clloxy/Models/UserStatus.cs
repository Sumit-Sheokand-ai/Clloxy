namespace Clloxy.Models
{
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
}
