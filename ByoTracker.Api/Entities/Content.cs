namespace ByoTracker.Api.Entities;

public class Content : BaseEntity
{
    public string ContentCode { get; set; } = string.Empty;   // CNT-ID0001
    public string Title { get; set; } = string.Empty;
    public string Platform { get; set; } = "Instagram";       // Instagram | LinkedIn | YouTube | TikTok | Website
    public string Pillar { get; set; } = "Project Stories";   // Sustainability | Project Stories | Events | Craft & Process
    public string Format { get; set; } = "Carousel";          // Carousel | Single Image | Reel | Image | Long Video
    public string ContentSource { get; set; } = "BYO Project"; // BYO Project | Event | Campaign | Editorial
    public string? RelatedEventCode { get; set; }
    public string? RelatedProjectName { get; set; }
    public DateTime? PublishDate { get; set; }
    public string? PicUserCode { get; set; }
    public string? Brief { get; set; }
    public string Status { get; set; } = "Planned";           // Planned | Production | In Review | Revision | Scheduled | Published

    // Navigation
    public Event? RelatedEvent { get; set; }
    public User? PicUser { get; set; }
}
