using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ByoTracker.Api.Controllers;
using ByoTracker.Api.Data;
using ByoTracker.Api.Dtos;
using ByoTracker.Api.Entities;
using ByoTracker.Api.Services;
using Xunit;

namespace ByoTracker.Tests;

public class SuperAdminLoginTests
{
    private static AppDbContext CreateDbContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(options);
    }

    private static IConfiguration CreateConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "BYO-Tracker-Test-Super-Secret-Key-At-Least-32-Chars!",
                ["Jwt:Issuer"] = "ByoTracker.Api",
                ["Jwt:Audience"] = "ByoTracker.Client",
                ["Jwt:ExpireMinutes"] = "60",
            })
            .Build();

    private static AuthController CreateController(AppDbContext db, IConfiguration config)
        => new(db, config, new OpaqueIdService(config));

    [Fact]
    public async Task DbSeeder_EnsuresByo9999SuperAdminExists_EvenWhenMenusAlreadyExist()
    {
        await using var db = CreateDbContext(nameof(DbSeeder_EnsuresByo9999SuperAdminExists_EvenWhenMenusAlreadyExist));

        // Pre-seed existing database state (Menus + Super Admin role + BYO-0001 user)
        var menu = new Menu { MenuCode = "MNU-0001", Key = "dashboard", Label = "Dashboard", SortOrder = 1 };
        var role = new Role { RoleCode = "RL-ID0001", Name = "Super Admin", Status = "Active" };
        db.Menus.Add(menu);
        db.Roles.Add(role);
        db.RoleMenuPermissions.Add(new RoleMenuPermission { RoleCode = role.RoleCode, MenuCode = menu.MenuCode });
        db.Users.Add(new User
        {
            UserCode = "BYO-0001",
            FullName = "System Administrator",
            Email = "branding@byoliving.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
            RoleCode = role.RoleCode,
            Status = "Active"
        });
        await db.SaveChangesAsync();

        await DbSeeder.SeedAsync(db);

        var superAdmin = await db.Users.FirstOrDefaultAsync(u => u.UserCode == "BYO-9999");
        Assert.NotNull(superAdmin);
        Assert.Equal("RL-ID0001", superAdmin!.RoleCode);
        Assert.Equal("Active", superAdmin.Status);
        Assert.True(BCrypt.Net.BCrypt.Verify("P@ssw0rd", superAdmin.PasswordHash));
    }

    [Fact]
    public async Task CredentialsLogin_ValidByo9999AndCaseInsensitiveUserId_ReturnsJwtAndMenus()
    {
        await using var db = CreateDbContext(nameof(CredentialsLogin_ValidByo9999AndCaseInsensitiveUserId_ReturnsJwtAndMenus));
        await DbSeeder.SeedAsync(db);

        var controller = CreateController(db, CreateConfig());
        var result = await controller.CredentialsLogin(new CredentialsLoginRequest(" byo-9999 ", "P@ssw0rd"));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<LoginResponse>(ok.Value);
        Assert.Equal("BYO-9999", payload.UserCode);
        Assert.Equal("Super Admin", payload.RoleName);
        Assert.False(string.IsNullOrWhiteSpace(payload.Token));
        Assert.NotEmpty(payload.AllowedMenus);
    }

    [Fact]
    public async Task CredentialsLogin_WrongPassword_ReturnsUnauthorized()
    {
        await using var db = CreateDbContext(nameof(CredentialsLogin_WrongPassword_ReturnsUnauthorized));
        await DbSeeder.SeedAsync(db);

        var controller = CreateController(db, CreateConfig());
        var result = await controller.CredentialsLogin(new CredentialsLoginRequest("BYO-9999", "WrongPass!"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task CredentialsLogin_NonSuperAdminUser_ReturnsUnauthorized()
    {
        await using var db = CreateDbContext(nameof(CredentialsLogin_NonSuperAdminUser_ReturnsUnauthorized));
        var role = new Role { RoleCode = "RL-ID0003", Name = "Branding Coordinator", Status = "Active" };
        db.Roles.Add(role);
        db.Users.Add(new User
        {
            UserCode = "BYO-0003",
            FullName = "Nabilah",
            Email = "nabilah@byoliving.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Secret123"),
            RoleCode = role.RoleCode,
            Status = "Active"
        });
        await db.SaveChangesAsync();

        var controller = CreateController(db, CreateConfig());
        var result = await controller.CredentialsLogin(new CredentialsLoginRequest("BYO-0003", "Secret123"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task CredentialsLogin_InactiveSuperAdmin_ReturnsUnauthorized()
    {
        await using var db = CreateDbContext(nameof(CredentialsLogin_InactiveSuperAdmin_ReturnsUnauthorized));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Super Admin", Status = "Active" };
        db.Roles.Add(role);
        db.Users.Add(new User
        {
            UserCode = "BYO-9999",
            FullName = "Super Admin",
            Email = "superadmin@byotracker.local",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("P@ssw0rd"),
            RoleCode = role.RoleCode,
            Status = "Inactive"
        });
        await db.SaveChangesAsync();

        var controller = CreateController(db, CreateConfig());
        var result = await controller.CredentialsLogin(new CredentialsLoginRequest("BYO-9999", "P@ssw0rd"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }
}
