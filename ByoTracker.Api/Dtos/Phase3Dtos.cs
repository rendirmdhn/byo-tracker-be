namespace ByoTracker.Api.Dtos;

public record EventOptionDto(string Id, string EventCode, string Title);

public record ContentSummaryMetricsDto(
    int PlannedCount,
    int InProductionCount,
    int PendingReviewCount,
    int PublishedCount
);

public record ContentListDto(
    string Id,
    string ContentCode,
    string Title,
    string Platform,
    string Pillar,
    string Format,
    string ContentSource,
    string? RelatedEventId,
    string? RelatedProjectName,
    DateTime? PublishDate,
    string? PicUserId,
    string PicName,
    string Status
);

public record ContentDetailDto(
    string Id,
    string ContentCode,
    string Title,
    string Platform,
    string Pillar,
    string Format,
    string ContentSource,
    string? RelatedEventId,
    string? RelatedProjectName,
    DateTime? PublishDate,
    string? PicUserId,
    string PicName,
    string? Brief,
    string Status
);

public record ContentsPagedResponse(
    List<ContentListDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    ContentSummaryMetricsDto Metrics
);

public record SaveContentRequest(
    string Title,
    string Platform,
    string Pillar,
    string Format,
    string ContentSource,
    string? RelatedEventId,
    string? RelatedProjectName,
    DateTime? PublishDate,
    string? PicUserId,
    string? Brief,
    string Status
);
