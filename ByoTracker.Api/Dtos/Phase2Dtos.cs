namespace ByoTracker.Api.Dtos;

public record UserOptionDto(string Id, string UserCode, string FullName, string Email);

// ---- Dashboard ----
public record DashboardSummaryDto(
    int ActiveProjectsCount,
    int MyOpenTasksCount,
    int MyDueThisWeekCount,
    int OverdueTasksCount,
    int PendingApprovalCount,
    List<DashboardTaskItemDto> MyTasks,
    List<DashboardEventItemDto> UpcomingEvents,
    List<DashboardProjectItemDto> ActiveProjects,
    List<DashboardAttentionItemDto> NeedsAttention,
    ContentPipelineCountsDto ContentPipeline
);

public record DashboardTaskItemDto(
    string Id,
    string EventId,
    string TaskName,
    string EventTitle,
    DateTime? DueDate,
    string Status
);

public record DashboardEventItemDto(
    string Id,
    string EventCode,
    string Title,
    string Workstream,
    DateTime StartDate
);

public record DashboardProjectItemDto(
    string Id,
    string Title,
    string Workstream,
    int Progress
);

public record DashboardAttentionItemDto(
    string? EventId,
    string Title,
    string Context,
    string Severity
);

public record ContentPipelineCountsDto(
    int Planned,
    int InProduction,
    int InReview,
    int Scheduled,
    int Published
);

// ---- Events ----
public record EventSummaryMetricsDto(
    int TotalEvents,
    int UpcomingEvents,
    int OverdueTasks,
    int PendingApprovals
);

public record EventsPagedResponse(
    List<EventListDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    EventSummaryMetricsDto Metrics
);

public record EventListDto(
    string Id,
    string EventCode,
    string Title,
    string Category,
    DateTime StartDate,
    DateTime EndDate,
    string Workstream,
    string? PicUserId,
    string PicName,
    int Progress,
    string Status
);

public record EventDetailDto(
    string Id,
    string EventCode,
    string Title,
    string Category,
    string? Location,
    string EventType,
    string Status,
    DateTime? KickOffDate,
    DateTime StartDate,
    DateTime EndDate,
    string? PicUserId,
    string PicName,
    string? Theme,
    string? Description,
    string? KeyObjectives,
    decimal EstimatedBudget,
    decimal CommittedBudget,
    int Progress,
    List<WorkstreamProgressDto> Workstreams,
    List<MilestoneDto> Milestones,
    List<DashboardAttentionItemDto> NeedsAttention
);

public record WorkstreamProgressDto(
    string Workstream,
    int CompletedCount,
    int TotalCount,
    int Progress
);

public record MilestoneDto(
    string Id,
    DateTime MilestoneDate,
    string Title,
    bool IsCompleted
);

public record CreateMilestoneRequest(DateTime MilestoneDate, string Title);

public record CreateEventRequest(
    string Title,
    string Category,
    string? Location,
    string EventType,
    string Status,
    DateTime? KickOffDate,
    DateTime StartDate,
    DateTime EndDate,
    string? PicUserId,
    string? Theme,
    string? Description,
    string? KeyObjectives,
    decimal EstimatedBudget,
    decimal CommittedBudget = 0
);

public record UpdateEventRequest(
    string Title,
    string Category,
    string? Location,
    string EventType,
    string Status,
    DateTime? KickOffDate,
    DateTime StartDate,
    DateTime EndDate,
    string? PicUserId,
    string? Theme,
    string? Description,
    string? KeyObjectives,
    decimal EstimatedBudget,
    decimal CommittedBudget = 0
);

// ---- Tasks ----
public record EventTaskDto(
    string Id,
    string TaskCode,
    string EventId,
    string EventTitle,
    string TaskName,
    string Workstream,
    string? AssigneeUserId,
    string AssigneeName,
    DateTime? StartDate,
    DateTime? DueDate,
    string Priority,
    string Status,
    int Progress,
    string? Description,
    bool RequiresReview,
    string? ApproverRole,
    bool RequiresMeeting = false,
    string? CompletionSummary = null,
    DateTime? CompletedAt = null,
    int UpdatesCount = 0,
    int AttachmentsCount = 0,
    int MeetingsCount = 0
);

public record SaveTaskRequest(
    string TaskName,
    string Workstream,
    string? AssigneeUserId,
    DateTime? StartDate,
    DateTime? DueDate,
    string Priority,
    string Status,
    string? Description,
    bool RequiresReview,
    string? ApproverRole,
    bool RequiresMeeting = false
);

public record TaskUpdateDto(
    string Id,
    string AuthorName,
    string AuthorInitials,
    string Content,
    DateTime CreatedDate
);

public record TaskAttachmentDto(
    string Id,
    string AttachmentCode,
    string Category,
    string Title,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string StorageType,
    string StoredPath,
    string DriveFolderPath,
    string? DriveUrl,
    DateTime CreatedDate
);

public record TaskMeetingAttendeeDto(
    string AttendeeType,
    string? UserId,
    string? ContactId,
    string DisplayName,
    string Email
);

public record SaveTaskMeetingAttendeeItem(
    string AttendeeType,
    string? UserId,
    string? ContactId,
    string DisplayName,
    string Email
);

public record TaskMeetingDto(
    string Id,
    string MeetingCode,
    string Title,
    DateTime? MeetingDate,
    string? StartTime,
    string? EndTime,
    string Timezone,
    string MeetingType,
    string Status,
    bool GenerateGoogleMeet,
    string? GoogleMeetLink,
    string? LocationName,
    string? VenueAddress,
    string? GoogleMapsLink,
    string? Agenda,
    string? Outcome,
    string? SupportingDocLink,
    List<TaskMeetingAttendeeDto> Attendees,
    List<TaskAttachmentDto> SupportingAttachments,
    string? GoogleCalendarEventId = null,
    string? CalendarSyncWarning = null
);

public record SaveTaskMeetingRequest(
    string Title,
    DateTime? MeetingDate,
    string? StartTime,
    string? EndTime,
    string? Timezone,
    string MeetingType,
    bool GenerateGoogleMeet,
    string? GoogleMeetLink,
    string? LocationName,
    string? VenueAddress,
    string? GoogleMapsLink,
    string? Agenda,
    List<SaveTaskMeetingAttendeeItem> Attendees
);

public record UpdateMeetingOutcomeRequest(
    string Outcome,
    string? SupportingDocLink
);

public record TaskDetailDto(
    string Id,
    string TaskCode,
    string EventId,
    string EventCode,
    string EventTitle,
    string TaskName,
    string Workstream,
    string? AssigneeUserId,
    string AssigneeName,
    string AssigneeInitials,
    DateTime? StartDate,
    DateTime? DueDate,
    string Priority,
    string Status,
    int Progress,
    string? Description,
    bool RequiresReview,
    string? ApproverRole,
    bool RequiresMeeting,
    string? CompletionSummary,
    DateTime? CompletedAt,
    string CreatedByName,
    DateTime CreatedDate,
    DateTime? ModifiedDate,
    List<TaskUpdateDto> Updates,
    List<TaskAttachmentDto> Attachments,
    List<TaskMeetingDto> Meetings
);

public record AddTaskUpdateRequest(string Content);

public record CompleteTaskRequest(string CompletionSummary);

// ---- Contacts ----
public record ContactDto(
    string Id,
    string ContactCode,
    string FullName,
    string? Organization,
    string? Profession,
    string? Email,
    string? Whatsapp,
    string? BasedIn,
    string? Notes
);

public record SaveContactRequest(
    string FullName,
    string? Organization,
    string? Profession,
    string? Email,
    string? Whatsapp,
    string? BasedIn,
    string? Notes
);

// ---- Participants ----
public record ParticipantSummaryDto(
    int TotalParticipants,
    int ApprovedToInvite,
    int AwaitingResponse,
    int Confirmed,
    int CompleteDataCount
);

public record ParticipantsResponse(
    List<ParticipantListDto> Items,
    ParticipantSummaryDto Summary
);

public record ParticipantListDto(
    string Id,
    string ParticipantCode,
    string EventId,
    string FullName,
    string? Organization,
    string? Profession,
    string EventRole,
    string InvitationScope,
    string ParticipantStatus,
    string FundingType,
    string DataStatus,
    string PublicToken
);

public record ParticipantDetailDto(
    string Id,
    string ParticipantCode,
    string EventId,
    string? ContactId,
    string FullName,
    string? Organization,
    string? Profession,
    string? Email,
    string? Whatsapp,
    string? BasedIn,
    string EventRole,
    string InvitationScope,
    string ParticipantStatus,
    string FundingType,
    string? CoverageDetails,
    string DataStatus,
    string PublicToken,
    DateTime? FormSubmittedAt,
    string? FormSubmittedBy,
    string? EventPicUserId,
    string? EventPicUserCode,
    string EventPicName,
    string? FirstName,
    string? LastName,
    string? LegalFullName,
    string? Gender,
    string? Nationality,
    DateTime? DateOfBirth,
    string? IdentityDocumentType,
    string? IdentityDocumentName,
    string? IdentityDocumentStorageType,
    string? IdentityDocumentPath,
    string? IdentityDocumentUrl,
    bool HasIdentityDocument,
    bool RequiresInboundTravel,
    string? InboundTravelMode,
    string? DepartureCity,
    string? DepartureAirport,
    DateTime? PreferredArrival,
    string? PreferredArrivalTime,
    string? InboundTravelNotes,
    bool RequiresOutboundTravel,
    string? OutboundTravelMode,
    string? ReturnDestination,
    string? ArrivalAirport,
    DateTime? PreferredDeparture,
    string? PreferredDepartureTime,
    string? OutboundTravelNotes,
    string? TravelPreferences,
    bool RequiresAccommodation,
    DateTime? CheckIn,
    DateTime? CheckOut,
    string? RoomPreference,
    string? AccommodationNotes,
    string? DietaryRestrictions,
    string? AdditionalNotes,
    bool PrivacyAcknowledged
);

public record AddParticipantsFromContactsRequest(
    List<string> ContactIds,
    string EventRole,
    string InvitationScope,
    string ParticipantStatus,
    string FundingType
);

public record CreateNewParticipantRequest(
    string FullName,
    string? Organization,
    string? Profession,
    string? Email,
    string? Whatsapp,
    string? BasedIn,
    string EventRole,
    string InvitationScope,
    string ParticipantStatus,
    string FundingType,
    bool SaveToContactsDirectory
);

public record UpdateParticipantRequest(
    string EventRole,
    string InvitationScope,
    string ParticipantStatus,
    string FundingType,
    string? CoverageDetails
);

public record ParticipantPersonalInfoRequest(
    string? FirstName,
    string? LastName,
    string? LegalFullName,
    string? Nationality,
    DateTime? DateOfBirth,
    string? IdentityDocumentName,
    string? Email,
    string? Whatsapp,
    string? DepartureCity,
    string? ReturnDestination,
    DateTime? PreferredArrival,
    DateTime? PreferredDeparture,
    string? TravelPreferences,
    DateTime? CheckIn,
    DateTime? CheckOut,
    string? RoomPreference,
    string? DietaryRestrictions,
    string? AdditionalNotes,
    bool PrivacyAcknowledged,
    string? BasedIn = null,
    string? Gender = null,
    string? IdentityDocumentType = null,
    bool RequiresInboundTravel = false,
    string? InboundTravelMode = null,
    string? DepartureAirport = null,
    string? PreferredArrivalTime = null,
    string? InboundTravelNotes = null,
    bool RequiresOutboundTravel = false,
    string? OutboundTravelMode = null,
    string? ArrivalAirport = null,
    string? PreferredDepartureTime = null,
    string? OutboundTravelNotes = null,
    bool RequiresAccommodation = false,
    string? AccommodationNotes = null
);

public record PublicParticipantFormDto(
    string ParticipantName,
    string EventCode,
    string EventTitle,
    string? Location,
    DateTime StartDate,
    DateTime EndDate,
    string? FirstName,
    string? LastName,
    string? LegalFullName,
    string? Gender,
    string? Nationality,
    DateTime? DateOfBirth,
    string? IdentityDocumentType,
    string? IdentityDocumentName,
    string? IdentityDocumentStorageType,
    string? IdentityDocumentPath,
    string? IdentityDocumentUrl,
    bool HasIdentityDocument,
    string? Email,
    string? Whatsapp,
    string? BasedIn,
    bool RequiresInboundTravel,
    string? InboundTravelMode,
    string? DepartureCity,
    string? DepartureAirport,
    DateTime? PreferredArrival,
    string? PreferredArrivalTime,
    string? InboundTravelNotes,
    bool RequiresOutboundTravel,
    string? OutboundTravelMode,
    string? ReturnDestination,
    string? ArrivalAirport,
    DateTime? PreferredDeparture,
    string? PreferredDepartureTime,
    string? OutboundTravelNotes,
    string? TravelPreferences,
    bool RequiresAccommodation,
    DateTime? CheckIn,
    DateTime? CheckOut,
    string? RoomPreference,
    string? AccommodationNotes,
    string? DietaryRestrictions,
    string? AdditionalNotes,
    bool PrivacyAcknowledged
);

public record NotificationDto(
    string Id,
    string? EventId,
    string? ParticipantId,
    string Title,
    string Message,
    string TargetUrl,
    bool IsRead,
    DateTime CreatedDate
);

public record NotificationsResponse(
    int UnreadCount,
    List<NotificationDto> Items
);

// ---- Activities ----
public record ActivityParticipantDto(
    string ContactId,
    string ContactCode,
    string FullName,
    string? Organization,
    string? Profession,
    string Scope,
    string RsvpStatus,
    bool IsInvitedRecipient = false,
    bool InvitationSent = false,
    int ConfirmedPax = 0,
    string? DietaryRequirements = null,
    string? AdditionalGuestName = null,
    string? AdditionalGuestDietary = null,
    DateTime? RespondedAt = null,
    string? RsvpToken = null
);

public record ActivityParticipantOptionDto(
    string ContactId,
    string ContactCode,
    string FullName,
    string? Organization,
    string? Profession,
    string Scope
);

public record EventActivityDto(
    string Id,
    string ActivityCode,
    string EventId,
    string Title,
    DateTime ActivityDate,
    string StartTime,
    string EndTime,
    string DurationLabel,
    string ActivityType,
    string? PicUserId,
    string PicName,
    string PicInitials,
    string Status,
    string? Location,
    string? Address,
    string? GoogleMapsLink,
    bool RsvpEnabled,
    string? Notes,
    int ParticipantCount,
    int AttendingCount,
    int PendingCount,
    int DeclinedCount,
    List<ActivityParticipantDto> Participants,
    string InvitationStatus = "Not Prepared",
    string? InvitationTitle = null,
    DateTime? RsvpDeadline = null,
    int MaxAttendeesPerInvitation = 1,
    string? InvitationArtworkName = null,
    string? InvitationArtworkUrl = null,
    string? InvitationMessage = null,
    int TotalRecipientsCount = 0,
    int InvitationSentCount = 0,
    int RsvpResponsesCount = 0,
    int ConfirmedPaxTotal = 0,
    int ExpectedPaxTotal = 0
);

public record ActivitySummaryMetricsDto(
    int TotalDays,
    int TotalActivities,
    int RsvpEnabledCount
);

public record EventActivitiesResponse(
    List<EventActivityDto> Items,
    ActivitySummaryMetricsDto Metrics
);

public record ActivityParticipantSelectionItem(
    string ContactId,
    string Scope
);

public record SaveActivityRequest(
    string Title,
    DateTime ActivityDate,
    string StartTime,
    string EndTime,
    string ActivityType,
    string? PicUserId,
    string Status,
    string? Location,
    string? Address,
    string? GoogleMapsLink,
    bool RsvpEnabled,
    string? Notes,
    List<ActivityParticipantSelectionItem> Participants
);

public record SaveActivityInvitationRequest(
    string InvitationTitle,
    DateTime? RsvpDeadline,
    int MaxAttendeesPerInvitation,
    string? InvitationMessage,
    List<string> RecipientContactIds,
    bool Publish
);

public record UpdateActivityRsvpRequest(
    string RsvpStatus,
    int ConfirmedPax,
    string? DietaryRequirements,
    string? AdditionalGuestName,
    string? AdditionalGuestDietary,
    bool Reset = false
);

public record PublicActivityRsvpDto(
    string RecipientName,
    string? RecipientOrganization,
    string InvitationTitle,
    string EventTitle,
    string ActivityTitle,
    DateTime ActivityDate,
    string StartTime,
    string EndTime,
    string? Location,
    string? Address,
    string? GoogleMapsLink,
    DateTime? RsvpDeadline,
    bool IsPastDeadline,
    string InvitationStatus,
    int MaxAttendeesPerInvitation,
    string? InvitationArtworkUrl,
    string PersonalizedGreeting,
    string CurrentRsvpStatus,
    int ConfirmedPax,
    string? DietaryRequirements,
    string? AdditionalGuestName,
    string? AdditionalGuestDietary,
    DateTime? RespondedAt
);

public record SubmitPublicActivityRsvpRequest(
    bool WillAttend,
    int ConfirmedPax,
    string? PrimaryGuestName,
    string? DietaryRequirements,
    string? AdditionalGuestName,
    string? AdditionalGuestDietary
);
