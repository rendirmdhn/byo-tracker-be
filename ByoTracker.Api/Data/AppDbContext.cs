using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Entities;

namespace ByoTracker.Api.Data;

public class AppDbContext : DbContext
{
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public AppDbContext(DbContextOptions<AppDbContext> options,
                        IHttpContextAccessor? httpContextAccessor = null)
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Menu> Menus => Set<Menu>();
    public DbSet<RoleMenuPermission> RoleMenuPermissions => Set<RoleMenuPermission>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventTask> EventTasks => Set<EventTask>();
    public DbSet<TaskUpdate> TaskUpdates => Set<TaskUpdate>();
    public DbSet<TaskAttachment> TaskAttachments => Set<TaskAttachment>();
    public DbSet<TaskMeeting> TaskMeetings => Set<TaskMeeting>();
    public DbSet<TaskMeetingAttendee> TaskMeetingAttendees => Set<TaskMeetingAttendee>();
    public DbSet<EventMilestone> EventMilestones => Set<EventMilestone>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<EventParticipant> EventParticipants => Set<EventParticipant>();
    public DbSet<EventActivity> EventActivities => Set<EventActivity>();
    public DbSet<EventActivityParticipant> EventActivityParticipants => Set<EventActivityParticipant>();
    public DbSet<Content> Contents => Set<Content>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---- Sequences for auto-generated codes ----
        modelBuilder.HasSequence<int>("UserCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("RoleCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("MenuCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("EventCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("TaskCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("ContactCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("ParticipantCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("ContentCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("ActivityCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("AttachmentCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);
        modelBuilder.HasSequence<int>("MeetingCodeSeq", schema: "dbo")
            .StartsAt(1).IncrementsBy(1);

        // ---- User ----
        modelBuilder.Entity<User>(e =>
        {
            e.HasAlternateKey(u => u.UserCode);
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.UserCode).HasMaxLength(20);
            e.Property(u => u.RoleCode).HasMaxLength(20);
            e.Property(u => u.FullName).HasMaxLength(200);
            e.Property(u => u.Email).HasMaxLength(200);
            e.Property(u => u.PasswordHash).HasMaxLength(500);
            e.Property(u => u.Status).HasMaxLength(20);
            e.Property(u => u.GoogleRefreshToken).HasMaxLength(1000);
            e.Property(u => u.CreatedBy).HasMaxLength(100);
            e.Property(u => u.ModifiedBy).HasMaxLength(100);
            e.HasOne(u => u.Role)
             .WithMany(r => r.Users)
             .HasForeignKey(u => u.RoleCode)
             .HasPrincipalKey(r => r.RoleCode)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- Role ----
        modelBuilder.Entity<Role>(e =>
        {
            e.HasAlternateKey(r => r.RoleCode);
            e.Property(r => r.RoleCode).HasMaxLength(20);
            e.Property(r => r.Name).HasMaxLength(100);
            e.Property(r => r.Description).HasMaxLength(500);
            e.Property(r => r.Status).HasMaxLength(20);
            e.Property(r => r.CreatedBy).HasMaxLength(100);
            e.Property(r => r.ModifiedBy).HasMaxLength(100);
        });

        // ---- Menu ----
        modelBuilder.Entity<Menu>(e =>
        {
            e.HasAlternateKey(m => m.MenuCode);
            e.HasIndex(m => m.Key).IsUnique();
            e.Property(m => m.MenuCode).HasMaxLength(20);
            e.Property(m => m.ParentCode).HasMaxLength(20);
            e.Property(m => m.Key).HasMaxLength(50);
            e.Property(m => m.Label).HasMaxLength(100);
            e.Property(m => m.Icon).HasMaxLength(50);
            e.Property(m => m.Route).HasMaxLength(200);
            e.Property(m => m.GroupName).HasMaxLength(100);
            e.Property(m => m.CreatedBy).HasMaxLength(100);
            e.Property(m => m.ModifiedBy).HasMaxLength(100);
            e.HasOne(m => m.Parent)
             .WithMany(m => m.Children)
             .HasForeignKey(m => m.ParentCode)
             .HasPrincipalKey(m => m.MenuCode)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- RoleMenuPermission (composite key) ----
        modelBuilder.Entity<RoleMenuPermission>(e =>
        {
            e.HasKey(rmp => new { rmp.RoleCode, rmp.MenuCode });
            e.Property(rmp => rmp.RoleCode).HasMaxLength(20);
            e.Property(rmp => rmp.MenuCode).HasMaxLength(20);
            e.Property(rmp => rmp.CreatedBy).HasMaxLength(100);
            e.Property(rmp => rmp.ModifiedBy).HasMaxLength(100);
            e.HasOne(rmp => rmp.Role)
             .WithMany(r => r.RoleMenuPermissions)
             .HasForeignKey(rmp => rmp.RoleCode)
             .HasPrincipalKey(r => r.RoleCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(rmp => rmp.Menu)
             .WithMany(m => m.RoleMenuPermissions)
             .HasForeignKey(rmp => rmp.MenuCode)
             .HasPrincipalKey(m => m.MenuCode)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Event ----
        modelBuilder.Entity<Event>(e =>
        {
            e.HasAlternateKey(ev => ev.EventCode);
            e.Property(ev => ev.EventCode).HasMaxLength(20);
            e.Property(ev => ev.PicUserCode).HasMaxLength(20);
            e.Property(ev => ev.Title).HasMaxLength(250);
            e.Property(ev => ev.Category).HasMaxLength(80);
            e.Property(ev => ev.Location).HasMaxLength(200);
            e.Property(ev => ev.EventType).HasMaxLength(80);
            e.Property(ev => ev.Phase).HasMaxLength(80);
            e.Property(ev => ev.Status).HasMaxLength(40);
            e.Property(ev => ev.Theme).HasMaxLength(300);
            e.Property(ev => ev.EstimatedBudget).HasPrecision(18, 2);
            e.Property(ev => ev.CommittedBudget).HasPrecision(18, 2);
            e.Property(ev => ev.CreatedBy).HasMaxLength(100);
            e.Property(ev => ev.ModifiedBy).HasMaxLength(100);
            e.HasOne(ev => ev.PicUser)
             .WithMany()
             .HasForeignKey(ev => ev.PicUserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---- EventTask ----
        modelBuilder.Entity<EventTask>(e =>
        {
            e.HasAlternateKey(t => t.TaskCode);
            e.Property(t => t.TaskCode).HasMaxLength(20);
            e.Property(t => t.EventCode).HasMaxLength(20);
            e.Property(t => t.AssigneeUserCode).HasMaxLength(20);
            e.Property(t => t.TaskName).HasMaxLength(250);
            e.Property(t => t.Workstream).HasMaxLength(100);
            e.Property(t => t.Priority).HasMaxLength(20);
            e.Property(t => t.Status).HasMaxLength(40);
            e.Property(t => t.ApproverRole).HasMaxLength(100);
            e.Property(t => t.CreatedBy).HasMaxLength(100);
            e.Property(t => t.ModifiedBy).HasMaxLength(100);
            e.HasOne(t => t.Event)
             .WithMany(ev => ev.Tasks)
             .HasForeignKey(t => t.EventCode)
             .HasPrincipalKey(ev => ev.EventCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(t => t.AssigneeUser)
             .WithMany()
             .HasForeignKey(t => t.AssigneeUserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---- EventMilestone ----
        modelBuilder.Entity<EventMilestone>(e =>
        {
            e.Property(m => m.EventCode).HasMaxLength(20);
            e.Property(m => m.Title).HasMaxLength(250);
            e.Property(m => m.CreatedBy).HasMaxLength(100);
            e.Property(m => m.ModifiedBy).HasMaxLength(100);
            e.HasOne(m => m.Event)
             .WithMany(ev => ev.Milestones)
             .HasForeignKey(m => m.EventCode)
             .HasPrincipalKey(ev => ev.EventCode)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Contact ----
        modelBuilder.Entity<Contact>(e =>
        {
            e.HasAlternateKey(c => c.ContactCode);
            e.Property(c => c.ContactCode).HasMaxLength(20);
            e.Property(c => c.FullName).HasMaxLength(200);
            e.Property(c => c.Organization).HasMaxLength(200);
            e.Property(c => c.Profession).HasMaxLength(150);
            e.Property(c => c.Email).HasMaxLength(200);
            e.Property(c => c.Whatsapp).HasMaxLength(60);
            e.Property(c => c.BasedIn).HasMaxLength(150);
            e.Property(c => c.CreatedBy).HasMaxLength(100);
            e.Property(c => c.ModifiedBy).HasMaxLength(100);
        });

        // ---- EventParticipant ----
        modelBuilder.Entity<EventParticipant>(e =>
        {
            e.HasAlternateKey(p => p.ParticipantCode);
            e.HasIndex(p => p.PublicToken).IsUnique();
            e.Property(p => p.ParticipantCode).HasMaxLength(20);
            e.Property(p => p.EventCode).HasMaxLength(20);
            e.Property(p => p.ContactCode).HasMaxLength(20);
            e.Property(p => p.PublicToken).HasMaxLength(64);
            e.Property(p => p.FullName).HasMaxLength(200);
            e.Property(p => p.Organization).HasMaxLength(200);
            e.Property(p => p.Profession).HasMaxLength(150);
            e.Property(p => p.Email).HasMaxLength(200);
            e.Property(p => p.Whatsapp).HasMaxLength(60);
            e.Property(p => p.BasedIn).HasMaxLength(150);
            e.Property(p => p.EventRole).HasMaxLength(60);
            e.Property(p => p.InvitationScope).HasMaxLength(60);
            e.Property(p => p.ApprovalStatus).HasMaxLength(40);
            e.Property(p => p.ParticipantStatus).HasMaxLength(40);
            e.Property(p => p.FundingType).HasMaxLength(40);
            e.Property(p => p.DataStatus).HasMaxLength(40);
            e.Property(p => p.FirstName).HasMaxLength(100);
            e.Property(p => p.LastName).HasMaxLength(100);
            e.Property(p => p.LegalFullName).HasMaxLength(200);
            e.Property(p => p.Gender).HasMaxLength(40);
            e.Property(p => p.Nationality).HasMaxLength(100);
            e.Property(p => p.IdentityDocumentType).HasMaxLength(60);
            e.Property(p => p.IdentityDocumentName).HasMaxLength(250);
            e.Property(p => p.IdentityDocumentStorageType).HasMaxLength(30);
            e.Property(p => p.IdentityDocumentPath).HasMaxLength(500);
            e.Property(p => p.IdentityDocumentDriveFileId).HasMaxLength(150);
            e.Property(p => p.IdentityDocumentUrl).HasMaxLength(500);
            e.Property(p => p.IdentityDocumentContentType).HasMaxLength(100);
            e.Property(p => p.InboundTravelMode).HasMaxLength(60);
            e.Property(p => p.DepartureCity).HasMaxLength(150);
            e.Property(p => p.DepartureAirport).HasMaxLength(200);
            e.Property(p => p.PreferredArrivalTime).HasMaxLength(60);
            e.Property(p => p.OutboundTravelMode).HasMaxLength(60);
            e.Property(p => p.ReturnDestination).HasMaxLength(150);
            e.Property(p => p.ArrivalAirport).HasMaxLength(200);
            e.Property(p => p.PreferredDepartureTime).HasMaxLength(60);
            e.Property(p => p.RoomPreference).HasMaxLength(100);
            e.Property(p => p.CreatedBy).HasMaxLength(100);
            e.Property(p => p.ModifiedBy).HasMaxLength(100);
            e.HasOne(p => p.Event)
             .WithMany(ev => ev.Participants)
             .HasForeignKey(p => p.EventCode)
             .HasPrincipalKey(ev => ev.EventCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Contact)
             .WithMany(c => c.EventParticipations)
             .HasForeignKey(p => p.ContactCode)
             .HasPrincipalKey(c => c.ContactCode)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---- Content ----
        modelBuilder.Entity<Content>(e =>
        {
            e.HasIndex(c => c.ContentCode).IsUnique();
            e.Property(c => c.ContentCode).HasMaxLength(20);
            e.Property(c => c.RelatedEventCode).HasMaxLength(20);
            e.Property(c => c.PicUserCode).HasMaxLength(20);
            e.Property(c => c.Title).HasMaxLength(250);
            e.Property(c => c.Platform).HasMaxLength(50);
            e.Property(c => c.Pillar).HasMaxLength(80);
            e.Property(c => c.Format).HasMaxLength(80);
            e.Property(c => c.ContentSource).HasMaxLength(80);
            e.Property(c => c.RelatedProjectName).HasMaxLength(200);
            e.Property(c => c.Status).HasMaxLength(40);
            e.Property(c => c.CreatedBy).HasMaxLength(100);
            e.Property(c => c.ModifiedBy).HasMaxLength(100);
            e.HasOne(c => c.RelatedEvent)
             .WithMany()
             .HasForeignKey(c => c.RelatedEventCode)
             .HasPrincipalKey(ev => ev.EventCode)
             .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(c => c.PicUser)
             .WithMany()
             .HasForeignKey(c => c.PicUserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---- Notification ----
        modelBuilder.Entity<Notification>(e =>
        {
            e.Property(n => n.UserCode).HasMaxLength(20);
            e.Property(n => n.EventCode).HasMaxLength(20);
            e.Property(n => n.ParticipantCode).HasMaxLength(20);
            e.Property(n => n.Title).HasMaxLength(200);
            e.Property(n => n.Message).HasMaxLength(500);
            e.Property(n => n.TargetUrl).HasMaxLength(300);
            e.Property(n => n.CreatedBy).HasMaxLength(100);
            e.Property(n => n.ModifiedBy).HasMaxLength(100);
            e.HasOne(n => n.User)
             .WithMany()
             .HasForeignKey(n => n.UserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(n => n.Event)
             .WithMany()
             .HasForeignKey(n => n.EventCode)
             .HasPrincipalKey(ev => ev.EventCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(n => n.Participant)
             .WithMany()
             .HasForeignKey(n => n.ParticipantCode)
             .HasPrincipalKey(p => p.ParticipantCode)
             .OnDelete(DeleteBehavior.NoAction);
        });

        // ---- EventActivity ----
        modelBuilder.Entity<EventActivity>(e =>
        {
            e.HasAlternateKey(a => a.ActivityCode);
            e.Property(a => a.ActivityCode).HasMaxLength(20);
            e.Property(a => a.EventCode).HasMaxLength(20);
            e.Property(a => a.Title).HasMaxLength(250);
            e.Property(a => a.StartTime).HasMaxLength(10);
            e.Property(a => a.EndTime).HasMaxLength(10);
            e.Property(a => a.ActivityType).HasMaxLength(60);
            e.Property(a => a.PicUserCode).HasMaxLength(20);
            e.Property(a => a.Status).HasMaxLength(40);
            e.Property(a => a.Location).HasMaxLength(200);
            e.Property(a => a.Address).HasMaxLength(400);
            e.Property(a => a.GoogleMapsLink).HasMaxLength(500);
            e.Property(a => a.InvitationStatus).HasMaxLength(30).HasDefaultValue("Not Prepared");
            e.Property(a => a.InvitationTitle).HasMaxLength(250);
            e.Property(a => a.MaxAttendeesPerInvitation).HasDefaultValue(1);
            e.Property(a => a.InvitationArtworkName).HasMaxLength(260);
            e.Property(a => a.InvitationArtworkStorageType).HasMaxLength(30);
            e.Property(a => a.InvitationArtworkPath).HasMaxLength(500);
            e.Property(a => a.InvitationArtworkDriveFileId).HasMaxLength(200);
            e.Property(a => a.InvitationArtworkUrl).HasMaxLength(500);
            e.Property(a => a.CreatedBy).HasMaxLength(100);
            e.Property(a => a.ModifiedBy).HasMaxLength(100);
            e.HasOne(a => a.Event)
             .WithMany(ev => ev.Activities)
             .HasForeignKey(a => a.EventCode)
             .HasPrincipalKey(ev => ev.EventCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.PicUser)
             .WithMany()
             .HasForeignKey(a => a.PicUserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---- EventActivityParticipant ----
        modelBuilder.Entity<EventActivityParticipant>(e =>
        {
            e.HasIndex(ap => new { ap.ActivityCode, ap.ContactCode }).IsUnique();
            e.HasIndex(ap => ap.RsvpToken);
            e.Property(ap => ap.ActivityCode).HasMaxLength(20);
            e.Property(ap => ap.ContactCode).HasMaxLength(20);
            e.Property(ap => ap.Scope).HasMaxLength(60);
            e.Property(ap => ap.RsvpStatus).HasMaxLength(40);
            e.Property(ap => ap.RsvpToken).HasMaxLength(64);
            e.Property(ap => ap.DietaryRequirements).HasMaxLength(500);
            e.Property(ap => ap.AdditionalGuestName).HasMaxLength(200);
            e.Property(ap => ap.AdditionalGuestDietary).HasMaxLength(500);
            e.Property(ap => ap.RespondedBy).HasMaxLength(200);
            e.Property(ap => ap.CreatedBy).HasMaxLength(100);
            e.Property(ap => ap.ModifiedBy).HasMaxLength(100);
            e.HasOne(ap => ap.Activity)
             .WithMany(a => a.Participants)
             .HasForeignKey(ap => ap.ActivityCode)
             .HasPrincipalKey(a => a.ActivityCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(ap => ap.Contact)
             .WithMany()
             .HasForeignKey(ap => ap.ContactCode)
             .HasPrincipalKey(c => c.ContactCode)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ---- TaskUpdate ----
        modelBuilder.Entity<TaskUpdate>(e =>
        {
            e.Property(tu => tu.TaskCode).HasMaxLength(20);
            e.Property(tu => tu.AuthorUserCode).HasMaxLength(20);
            e.Property(tu => tu.CreatedBy).HasMaxLength(100);
            e.Property(tu => tu.ModifiedBy).HasMaxLength(100);
            e.HasOne(tu => tu.Task)
             .WithMany(t => t.Updates)
             .HasForeignKey(tu => tu.TaskCode)
             .HasPrincipalKey(t => t.TaskCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(tu => tu.AuthorUser)
             .WithMany()
             .HasForeignKey(tu => tu.AuthorUserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---- TaskMeeting ----
        modelBuilder.Entity<TaskMeeting>(e =>
        {
            e.HasAlternateKey(m => m.MeetingCode);
            e.Property(m => m.MeetingCode).HasMaxLength(20);
            e.Property(m => m.TaskCode).HasMaxLength(20);
            e.Property(m => m.Title).HasMaxLength(250);
            e.Property(m => m.StartTime).HasMaxLength(10);
            e.Property(m => m.EndTime).HasMaxLength(10);
            e.Property(m => m.Timezone).HasMaxLength(60);
            e.Property(m => m.MeetingType).HasMaxLength(30);
            e.Property(m => m.Status).HasMaxLength(30);
            e.Property(m => m.GoogleMeetLink).HasMaxLength(500);
            e.Property(m => m.GoogleCalendarEventId).HasMaxLength(200);
            e.Property(m => m.LocationName).HasMaxLength(200);
            e.Property(m => m.VenueAddress).HasMaxLength(400);
            e.Property(m => m.GoogleMapsLink).HasMaxLength(500);
            e.Property(m => m.SupportingDocLink).HasMaxLength(500);
            e.Property(m => m.CreatedBy).HasMaxLength(100);
            e.Property(m => m.ModifiedBy).HasMaxLength(100);
            e.HasOne(m => m.Task)
             .WithMany(t => t.Meetings)
             .HasForeignKey(m => m.TaskCode)
             .HasPrincipalKey(t => t.TaskCode)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ---- TaskMeetingAttendee ----
        modelBuilder.Entity<TaskMeetingAttendee>(e =>
        {
            e.Property(a => a.MeetingCode).HasMaxLength(20);
            e.Property(a => a.AttendeeType).HasMaxLength(30);
            e.Property(a => a.UserCode).HasMaxLength(20);
            e.Property(a => a.ContactCode).HasMaxLength(20);
            e.Property(a => a.DisplayName).HasMaxLength(200);
            e.Property(a => a.Email).HasMaxLength(200);
            e.Property(a => a.CreatedBy).HasMaxLength(100);
            e.Property(a => a.ModifiedBy).HasMaxLength(100);
            e.HasOne(a => a.Meeting)
             .WithMany(m => m.Attendees)
             .HasForeignKey(a => a.MeetingCode)
             .HasPrincipalKey(m => m.MeetingCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.User)
             .WithMany()
             .HasForeignKey(a => a.UserCode)
             .HasPrincipalKey(u => u.UserCode)
             .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(a => a.Contact)
             .WithMany()
             .HasForeignKey(a => a.ContactCode)
             .HasPrincipalKey(c => c.ContactCode)
             .OnDelete(DeleteBehavior.NoAction);
        });

        // ---- TaskAttachment ----
        modelBuilder.Entity<TaskAttachment>(e =>
        {
            e.HasAlternateKey(a => a.AttachmentCode);
            e.Property(a => a.AttachmentCode).HasMaxLength(20);
            e.Property(a => a.TaskCode).HasMaxLength(20);
            e.Property(a => a.Category).HasMaxLength(40);
            e.Property(a => a.MeetingCode).HasMaxLength(20);
            e.Property(a => a.Title).HasMaxLength(250);
            e.Property(a => a.FileName).HasMaxLength(260);
            e.Property(a => a.ContentType).HasMaxLength(120);
            e.Property(a => a.StorageType).HasMaxLength(30);
            e.Property(a => a.StoredPath).HasMaxLength(600);
            e.Property(a => a.DriveFolderPath).HasMaxLength(500);
            e.Property(a => a.DriveFileId).HasMaxLength(150);
            e.Property(a => a.DriveUrl).HasMaxLength(500);
            e.Property(a => a.CreatedBy).HasMaxLength(100);
            e.Property(a => a.ModifiedBy).HasMaxLength(100);
            e.HasOne(a => a.Task)
             .WithMany(t => t.Attachments)
             .HasForeignKey(a => a.TaskCode)
             .HasPrincipalKey(t => t.TaskCode)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Meeting)
             .WithMany(m => m.SupportingAttachments)
             .HasForeignKey(a => a.MeetingCode)
             .HasPrincipalKey(m => m.MeetingCode)
             .OnDelete(DeleteBehavior.NoAction);
        });
    }

    private readonly Dictionary<string, int> _inMemorySequences = new();

    public async Task<int> GetNextSequenceValueAsync(string sequenceName)
    {
        if (!Database.IsRelational())
        {
            var next = _inMemorySequences.TryGetValue(sequenceName, out var current) ? current + 1 : 1;
            _inMemorySequences[sequenceName] = next;
            return next;
        }

        var connection = Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await Database.OpenConnectionAsync();

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT NEXT VALUE FOR dbo.[{sequenceName}]";
        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var currentUser = _httpContextAccessor?.HttpContext?.User?
            .FindFirst("userCode")?.Value ?? "SYSTEM";

        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedBy = currentUser;
                    entry.Entity.CreatedDate = DateTime.UtcNow;
                    break;
                case EntityState.Modified:
                    entry.Property(e => e.CreatedBy).IsModified = false;
                    entry.Property(e => e.CreatedDate).IsModified = false;
                    entry.Entity.ModifiedBy = currentUser;
                    entry.Entity.ModifiedDate = DateTime.UtcNow;
                    break;
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
