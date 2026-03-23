namespace Clloxy.Models
{
    public record ChannelSummaryDto(
        string Id,
        string Name,
        string? AvatarUrl,
        string? LatestPostPreview,
        int UnreadCount);
}
