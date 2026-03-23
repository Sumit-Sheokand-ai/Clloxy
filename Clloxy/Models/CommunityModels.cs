namespace Clloxy.Models
{
    public class CommunityEventDto
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public DateTime StartTime { get; set; }
        public string? Location { get; set; }
        public int GoingCount { get; set; }
    }
}
