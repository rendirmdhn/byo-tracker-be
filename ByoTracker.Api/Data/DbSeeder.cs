using Microsoft.EntityFrameworkCore;
using ByoTracker.Api.Entities;

namespace ByoTracker.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        if (!await context.Menus.AnyAsync())
        {
            await SeedPhase1Async(context);
        }

        if (!await context.Events.AnyAsync())
        {
            await SeedPhase2Async(context);
        }

        if (!await context.Contents.AnyAsync())
        {
            await SeedPhase3Async(context);
        }

        // Migrate any legacy "Not Started" task status rows to "To Do"
        var legacyNotStarted = await context.EventTasks
            .Where(t => t.Status == "Not Started")
            .ToListAsync();
        if (legacyNotStarted.Count > 0)
        {
            foreach (var t in legacyNotStarted)
            {
                t.Status = "To Do";
            }
            await context.SaveChangesAsync();
        }

        await EnsureSuperAdminCredentialsUserAsync(context);
    }

    private static async Task EnsureSuperAdminCredentialsUserAsync(AppDbContext context)
    {
        var superAdminRole = await context.Roles
            .FirstOrDefaultAsync(r => r.Name == "Super Admin");
        if (superAdminRole == null)
        {
            return;
        }

        var existingUser = await context.Users
            .FirstOrDefaultAsync(u => u.UserCode == "BYO-9999");

        if (existingUser == null)
        {
            var defaultEmail = "superadmin@byotracker.local";
            var emailTaken = await context.Users
                .AnyAsync(u => u.Email.ToLower() == defaultEmail);
            var emailToUse = emailTaken ? "superadmin-byo9999@byotracker.local" : defaultEmail;

            context.Users.Add(new User
            {
                UserCode     = "BYO-9999",
                FullName     = "Super Admin",
                Email        = emailToUse,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("P@ssw0rd"),
                RoleCode     = superAdminRole.RoleCode,
                Status       = "Active"
            });
            await context.SaveChangesAsync();
        }
        else if (string.IsNullOrWhiteSpace(existingUser.PasswordHash))
        {
            existingUser.PasswordHash = BCrypt.Net.BCrypt.HashPassword("P@ssw0rd");
            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedPhase1Async(AppDbContext context)
    {

        // ========== 1. MENUS (parent first, then children) ==========
        async Task<string> NextMenuCode() => $"MNU-{await context.GetNextSequenceValueAsync("MenuCodeSeq"):D4}";

        var dashboard       = new Menu { MenuCode = await NextMenuCode(), Key = "dashboard",        Label = "Dashboard",              Icon = "LayoutDashboard", Route = "/dashboard",        SortOrder = 1 };
        var myTask          = new Menu { MenuCode = await NextMenuCode(), Key = "my-task",          Label = "My Task",                Icon = "CheckSquare",     Route = "/my-task",          SortOrder = 2 };
        var offlineBranding = new Menu { MenuCode = await NextMenuCode(), Key = "offline-branding", Label = "Offline Branding",       Icon = "Megaphone",                                    SortOrder = 3 };
        var onlineBranding  = new Menu { MenuCode = await NextMenuCode(), Key = "online-branding",  Label = "Online Branding",        Icon = "Globe",                                        SortOrder = 4 };
        var resources       = new Menu { MenuCode = await NextMenuCode(), Key = "resources",        Label = "Resources",              Icon = "Database",                                     SortOrder = 5 };
        var reports         = new Menu { MenuCode = await NextMenuCode(), Key = "reports",          Label = "Reports",                Icon = "PieChart",        Route = "/reports",          SortOrder = 6 };
        var appSettings     = new Menu { MenuCode = await NextMenuCode(), Key = "app-settings",     Label = "Application Settings",   Icon = "Settings",                                     SortOrder = 7 };

        context.Menus.AddRange(dashboard, myTask, offlineBranding, onlineBranding, resources, reports, appSettings);
        await context.SaveChangesAsync();

        // Children
        var childMenus = new List<Menu>
        {
            new() { MenuCode = await NextMenuCode(), Key = "events",                 Label = "Event & Initiatives",   Icon = "Calendar",   Route = "/events",                ParentCode = offlineBranding.MenuCode, SortOrder = 1 },
            new() { MenuCode = await NextMenuCode(), Key = "supporting-projects",    Label = "Supporting Projects",   Icon = "Briefcase",  Route = "/supporting-projects",   ParentCode = offlineBranding.MenuCode, SortOrder = 2 },

            new() { MenuCode = await NextMenuCode(), Key = "content",                Label = "Content Management",    Icon = "FileText",   Route = "/content",               ParentCode = onlineBranding.MenuCode,  SortOrder = 1 },
            new() { MenuCode = await NextMenuCode(), Key = "digital-documentation",  Label = "Digital Documentation", Icon = "FolderOpen", Route = "/digital-documentation", ParentCode = onlineBranding.MenuCode,  SortOrder = 2 },
            new() { MenuCode = await NextMenuCode(), Key = "marketing-analytics",    Label = "Marketing Analytics",   Icon = "BarChart3",  Route = "/marketing-analytics",   ParentCode = onlineBranding.MenuCode,  SortOrder = 3 },

            new() { MenuCode = await NextMenuCode(), Key = "library",                Label = "Digital Library",        Icon = "BookOpen",   Route = "/library",               ParentCode = resources.MenuCode,       SortOrder = 1 },
            new() { MenuCode = await NextMenuCode(), Key = "documents",              Label = "Documents & Templates", Icon = "File",       Route = "/documents",             ParentCode = resources.MenuCode,       SortOrder = 2 },
            new() { MenuCode = await NextMenuCode(), Key = "contacts",               Label = "Contacts Directory",    Icon = "Users",      Route = "/contacts",              ParentCode = resources.MenuCode,       SortOrder = 3 },

            new() { MenuCode = await NextMenuCode(), Key = "users",                  Label = "User Management",       Icon = "UserCog",    Route = "/settings/users",        ParentCode = appSettings.MenuCode,     SortOrder = 1 },
            new() { MenuCode = await NextMenuCode(), Key = "roles",                  Label = "Role Management",       Icon = "Shield",     Route = "/settings/roles",        ParentCode = appSettings.MenuCode,     SortOrder = 2 },
        };
        context.Menus.AddRange(childMenus);
        await context.SaveChangesAsync();

        // ========== 2. SUPER ADMIN ROLE ==========
        var roleSeq = await context.GetNextSequenceValueAsync("RoleCodeSeq");
        var superAdmin = new Role
        {
            RoleCode    = $"RL-ID{roleSeq:D4}",
            Name        = "Super Admin",
            Description = "Full access to all features",
            Status      = "Active"
        };
        context.Roles.Add(superAdmin);
        await context.SaveChangesAsync();

        // Assign ALL menus to Super Admin
        var allMenus = await context.Menus.ToListAsync();
        foreach (var menu in allMenus)
        {
            context.RoleMenuPermissions.Add(new RoleMenuPermission
            {
                RoleCode = superAdmin.RoleCode,
                MenuCode = menu.MenuCode
            });
        }
        await context.SaveChangesAsync();

        // ========== 3. DEFAULT ADMIN USER ==========
        var userSeq = await context.GetNextSequenceValueAsync("UserCodeSeq");
        var admin = new User
        {
            UserCode     = $"BYO-{userSeq:D4}",
            FullName     = "System Administrator",
            Email        = "admin@byotracker.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
            RoleCode     = superAdmin.RoleCode,
            Status       = "Active"
        };
        context.Users.Add(admin);
        await context.SaveChangesAsync();
    }

    private static async Task SeedPhase2Async(AppDbContext context)
    {
        var adminUser = await context.Users.OrderBy(u => u.Id).FirstOrDefaultAsync();
        var picCode = adminUser?.UserCode;

        // ========== 1. SAMPLE CONTACTS ==========
        var contacts = new List<Contact>
        {
            new() { ContactCode = $"CT-ID{await context.GetNextSequenceValueAsync("ContactCodeSeq"):D4}", FullName = "Ary Indra", Organization = "Studio Aboday", Profession = "Architect", Email = "ary@aboday.com", BasedIn = "Jakarta" },
            new() { ContactCode = $"CT-ID{await context.GetNextSequenceValueAsync("ContactCodeSeq"):D4}", FullName = "Robin Hartanto", Organization = "Independent", Profession = "Writer", Email = "robin@independent.id", BasedIn = "Jakarta" },
            new() { ContactCode = $"CT-ID{await context.GetNextSequenceValueAsync("ContactCodeSeq"):D4}", FullName = "Riana Alonge", Organization = "Design Anthology", Profession = "Writer", Email = "riana@designanthology.asia", BasedIn = "Hong Kong" },
            new() { ContactCode = $"CT-ID{await context.GetNextSequenceValueAsync("ContactCodeSeq"):D4}", FullName = "Fabian Ong", Organization = "Independent", Profession = "Photographer", BasedIn = "Singapore" },
            new() { ContactCode = $"CT-ID{await context.GetNextSequenceValueAsync("ContactCodeSeq"):D4}", FullName = "Januar Rianto", Organization = "Further Reading", Profession = "Publisher", Email = "januar@furtherreading.co", BasedIn = "Bandung" },
        };
        context.Contacts.AddRange(contacts);
        await context.SaveChangesAsync();

        // ========== 2. SAMPLE EVENTS ==========
        var ev1 = new Event
        {
            EventCode = $"PR-ID{await context.GetNextSequenceValueAsync("EventCodeSeq"):D4}",
            Title = "Nenun Ruang Design Camp",
            Category = "Workshop",
            Location = "Yogyakarta, Indonesia",
            EventType = "Invitation Only",
            Phase = "Preparation",
            Status = "Ongoing",
            KickOffDate = new DateTime(2026, 11, 1),
            StartDate = new DateTime(2027, 1, 15),
            EndDate = new DateTime(2027, 1, 20),
            PicUserCode = picCode,
            Theme = "Crafting Material Narratives",
            Description = "Annual multidisciplinary camp bringing together weavers, architects, and designers.",
            KeyObjectives = "Cross-disciplinary craft collaboration\nField research documentation",
            EstimatedBudget = 55000000m,
            CommittedBudget = 22000000m,
        };
        var ev2 = new Event
        {
            EventCode = $"PR-ID{await context.GetNextSequenceValueAsync("EventCodeSeq"):D4}",
            Title = "WOWRead Japan",
            Category = "Exhibition",
            Location = "Tokyo, Japan",
            EventType = "Public",
            Phase = "Project Planning",
            Status = "At Risk",
            KickOffDate = new DateTime(2026, 12, 1),
            StartDate = new DateTime(2027, 3, 12),
            EndDate = new DateTime(2027, 3, 16),
            PicUserCode = picCode,
            Theme = "Indonesian Craft in Dialogue",
            Description = "Curated reading room and woven showcase in Tokyo.",
            KeyObjectives = "International press engagement\nPartner gallery activation",
            EstimatedBudget = 120000000m,
            CommittedBudget = 45000000m,
        };
        var ev3 = new Event
        {
            EventCode = $"PR-ID{await context.GetNextSequenceValueAsync("EventCodeSeq"):D4}",
            Title = "ARCHIDEX 2027",
            Category = "Exhibition",
            Location = "Kuala Lumpur, Malaysia",
            EventType = "Public",
            Phase = "Concept Developing",
            Status = "Ongoing",
            KickOffDate = new DateTime(2027, 2, 1),
            StartDate = new DateTime(2027, 7, 28),
            EndDate = new DateTime(2027, 7, 31),
            PicUserCode = picCode,
            Theme = "Tectonic Surfaces",
            Description = "Regional exhibition booth featuring new woven architectural facades.",
            KeyObjectives = "Generate B2B specification leads\nShowcase sustainable rattan systems",
            EstimatedBudget = 95000000m,
            CommittedBudget = 15000000m,
        };
        var ev4 = new Event
        {
            EventCode = $"PR-ID{await context.GetNextSequenceValueAsync("EventCodeSeq"):D4}",
            Title = "Architecture Writers Festival",
            Category = "Festival",
            Location = "Salatiga, Indonesia",
            EventType = "Invitation Only",
            Phase = "Annual Planning",
            Status = "Ongoing",
            KickOffDate = new DateTime(2027, 9, 10),
            StartDate = new DateTime(2027, 11, 12),
            EndDate = new DateTime(2027, 11, 15),
            PicUserCode = picCode,
            Theme = "Reading Locality, Writing Architecture",
            Description = "Architecture Writer Festival (AWF) is a gathering around the ways architecture and place are observed, interpreted, documented, and communicated.",
            KeyObjectives = "Community building & interdisciplinary dialogue\nArchitectural literacy and contextual storytelling",
            EstimatedBudget = 75000000m,
            CommittedBudget = 30000000m,
        };

        context.Events.AddRange(ev1, ev2, ev3, ev4);
        await context.SaveChangesAsync();

        // ========== 3. SAMPLE TASKS (for Event 1 & Event 4) ==========
        var tasks = new List<EventTask>
        {
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev1.EventCode, TaskName = "Finalize annual event calendar", Workstream = "Concept & Program", AssigneeUserCode = picCode, DueDate = DateTime.UtcNow.Date, Priority = "High", Status = "In Progress", Progress = 60 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev1.EventCode, TaskName = "Review itinerary", Workstream = "Travel & Logistics", AssigneeUserCode = picCode, DueDate = DateTime.UtcNow.Date.AddDays(-1), Priority = "High", Status = "In Progress", Progress = 40, RequiresReview = true, ApproverRole = "Management" },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Curate festival panel topics", Workstream = "Concept & Program", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 5), Priority = "Medium", Status = "Completed", Progress = 100 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Research travel & accommodation costs", Workstream = "Finance & Budget", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 12), Priority = "High", Status = "Completed", Progress = 100 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Prepare RAB", Workstream = "Finance & Budget", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 14), Priority = "High", Status = "Completed", Progress = 100 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "RAB review & approval", Workstream = "Finance & Budget", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 17), Priority = "High", Status = "In Review", Progress = 80, RequiresReview = true, ApproverRole = "Management" },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Prepare SPD", Workstream = "Finance & Budget", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 18), Priority = "High", Status = "In Progress", Progress = 40 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Submit RAB & SPD", Workstream = "Finance & Budget", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 20), Priority = "Medium", Status = "To Do", Progress = 0 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Confirm keynote speakers", Workstream = "Participants & Partners", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 25), Priority = "High", Status = "Completed", Progress = 100 },
            new() { TaskCode = $"TSK-{await context.GetNextSequenceValueAsync("TaskCodeSeq"):D4}", EventCode = ev4.EventCode, TaskName = "Prepare event visual identity", Workstream = "Creative & Publication", AssigneeUserCode = picCode, DueDate = new DateTime(2027, 10, 28), Priority = "Medium", Status = "In Progress", Progress = 25 },
        };
        context.EventTasks.AddRange(tasks);

        // ========== 4. MILESTONES ==========
        context.EventMilestones.AddRange(
            new EventMilestone { EventCode = ev4.EventCode, MilestoneDate = new DateTime(2027, 10, 22), Title = "RAB final approval" },
            new EventMilestone { EventCode = ev4.EventCode, MilestoneDate = new DateTime(2027, 10, 28), Title = "Participants confirmation" },
            new EventMilestone { EventCode = ev4.EventCode, MilestoneDate = new DateTime(2027, 11, 4), Title = "Final operational briefing" },
            new EventMilestone { EventCode = ev4.EventCode, MilestoneDate = new DateTime(2027, 11, 11), Title = "Event execution" }
        );

        // ========== 5. SAMPLE PARTICIPANTS ==========
        context.EventParticipants.AddRange(
            new EventParticipant
            {
                ParticipantCode = $"PRT-{await context.GetNextSequenceValueAsync("ParticipantCodeSeq"):D4}",
                EventCode = ev4.EventCode, ContactCode = contacts[0].ContactCode,
                FullName = contacts[0].FullName, Organization = contacts[0].Organization, Profession = contacts[0].Profession, Email = contacts[0].Email, BasedIn = contacts[0].BasedIn,
                EventRole = "Collaborator", InvitationScope = "Partial Program", ParticipantStatus = "Confirmed", FundingType = "Self-Funded", DataStatus = "Complete",
                LegalFullName = "Ary Indra", Nationality = "Indonesia"
            },
            new EventParticipant
            {
                ParticipantCode = $"PRT-{await context.GetNextSequenceValueAsync("ParticipantCodeSeq"):D4}",
                EventCode = ev4.EventCode, ContactCode = contacts[1].ContactCode,
                FullName = contacts[1].FullName, Organization = contacts[1].Organization, Profession = contacts[1].Profession, Email = contacts[1].Email, BasedIn = contacts[1].BasedIn,
                EventRole = "Speaker", InvitationScope = "Full Program", ApprovalStatus = "Approved", ParticipantStatus = "Confirmed", FundingType = "Full-Funded", DataStatus = "Complete",
                LegalFullName = "Robin Hartanto", Nationality = "Indonesia"
            },
            new EventParticipant
            {
                ParticipantCode = $"PRT-{await context.GetNextSequenceValueAsync("ParticipantCodeSeq"):D4}",
                EventCode = ev4.EventCode, ContactCode = contacts[3].ContactCode,
                FullName = contacts[3].FullName, Organization = contacts[3].Organization, Profession = contacts[3].Profession, BasedIn = contacts[3].BasedIn,
                EventRole = "Speaker", InvitationScope = "Full Program", ApprovalStatus = "Approved", ParticipantStatus = "Confirmed", FundingType = "Partial-Funded",
                CoverageDetails = "Round-trip flights covered.\nAccommodation covered from 12-15 November.\nAdditional hotel nights are self-funded.\nOfficial event transportation and meals covered.",
                DataStatus = "Incomplete"
            },
            new EventParticipant
            {
                ParticipantCode = $"PRT-{await context.GetNextSequenceValueAsync("ParticipantCodeSeq"):D4}",
                EventCode = ev4.EventCode, ContactCode = contacts[4].ContactCode,
                FullName = contacts[4].FullName, Organization = contacts[4].Organization, Profession = contacts[4].Profession, Email = contacts[4].Email, BasedIn = contacts[4].BasedIn,
                EventRole = "Speaker", InvitationScope = "Full Program", ParticipantStatus = "Contacted", FundingType = "Full-Funded",
                DataStatus = "Not Requested"
            }
        );

        await context.SaveChangesAsync();
    }

    private static async Task SeedPhase3Async(AppDbContext context)
    {
        var adminUser = await context.Users.OrderBy(u => u.Id).FirstOrDefaultAsync();
        var picCode = adminUser?.UserCode;
        var awfEvent = await context.Events.FirstOrDefaultAsync(e => e.Title.Contains("Architecture Writers Festival"));

        var contents = new List<Content>
        {
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "The Afterlife of Materials",
                Platform = "Instagram",
                Pillar = "Sustainability",
                Format = "Carousel",
                ContentSource = "BYO Project",
                RelatedProjectName = "WOW",
                PublishDate = new DateTime(2027, 11, 2),
                PicUserCode = picCode,
                Brief = "Highlight circular material reuse across recent architectural installations.",
                Status = "Published"
            },
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "Potato Head - Material Stories",
                Platform = "Instagram",
                Pillar = "Project Stories",
                Format = "Carousel",
                ContentSource = "BYO Project",
                RelatedProjectName = "Potato Head Bali",
                PublishDate = new DateTime(2027, 11, 5),
                PicUserCode = picCode,
                Brief = "Storytelling behind woven wall panels and local artisan collaboration.",
                Status = "Published"
            },
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "AWF 2027 - Announcement",
                Platform = "Instagram",
                Pillar = "Events",
                Format = "Single Image",
                ContentSource = "Event",
                RelatedEventCode = awfEvent?.EventCode,
                RelatedProjectName = awfEvent?.Title ?? "Architecture Writers Festival",
                PublishDate = new DateTime(2027, 11, 8),
                PicUserCode = picCode,
                Brief = "Official announcement visual and keynote lineup teaser for AWF 2027.",
                Status = "Scheduled"
            },
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "Behind the Weaving Process",
                Platform = "Instagram",
                Pillar = "Craft & Process",
                Format = "Reel",
                ContentSource = "Editorial",
                PublishDate = new DateTime(2027, 11, 10),
                PicUserCode = picCode,
                Brief = "Short reel documenting artisan hand-weaving techniques in the studio.",
                Status = "In Review"
            },
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "Reading Place, Writing Arch",
                Platform = "LinkedIn",
                Pillar = "Events",
                Format = "Image",
                ContentSource = "Event",
                RelatedEventCode = awfEvent?.EventCode,
                RelatedProjectName = awfEvent?.Title ?? "Architecture Writers Festival",
                PublishDate = new DateTime(2027, 11, 12),
                PicUserCode = picCode,
                Brief = "Editorial essay introducing the curatorial theme of AWF 2027.",
                Status = "Production"
            },
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "Changi Airport - Project Feat",
                Platform = "Instagram",
                Pillar = "Sustainability",
                Format = "Carousel",
                ContentSource = "BYO Project",
                RelatedProjectName = "Changi Terminal Showcase",
                PublishDate = new DateTime(2027, 11, 21),
                PicUserCode = picCode,
                Brief = "Feature post covering acoustic and biophilic woven installations.",
                Status = "Revision"
            },
            new()
            {
                ContentCode = $"CNT-ID{await context.GetNextSequenceValueAsync("ContentCodeSeq"):D4}",
                Title = "AWF Salatiga - Event Recap",
                Platform = "YouTube",
                Pillar = "Sustainability",
                Format = "Long Video",
                ContentSource = "Event",
                RelatedEventCode = awfEvent?.EventCode,
                RelatedProjectName = awfEvent?.Title ?? "Architecture Writers Festival",
                PublishDate = new DateTime(2027, 11, 28),
                PicUserCode = picCode,
                Brief = "Post-event documentary recap featuring speaker interviews in Salatiga.",
                Status = "Planned"
            }
        };

        context.Contents.AddRange(contents);
        await context.SaveChangesAsync();
    }
}
