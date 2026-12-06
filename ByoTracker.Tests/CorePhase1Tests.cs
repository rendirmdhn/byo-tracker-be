using System.Security.Claims;
using Microsoft.AspNetCore.Http;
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

public class CorePhase1Tests
{
    private static AppDbContext CreateInMemoryContext(string dbName, string? currentUserCode = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        IHttpContextAccessor? accessor = null;
        if (currentUserCode != null)
        {
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim("userCode", currentUserCode),
                    new Claim("sub", "1")
                }, "TestAuth"))
            };
            accessor = new HttpContextAccessor { HttpContext = httpContext };
        }

        return new AppDbContext(options, accessor);
    }

    private static IConfiguration CreateTestConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "Test-Super-Secret-Key-At-Least-32-Characters!!",
                ["Jwt:Issuer"] = "ByoTracker.Test",
                ["Jwt:Audience"] = "ByoTracker.Client",
                ["Jwt:ExpireMinutes"] = "60"
            })
            .Build();

    [Fact]
    public async Task AuditColumns_ArePopulatedOnAddAndModify()
    {
        await using var db = CreateInMemoryContext(nameof(AuditColumns_ArePopulatedOnAddAndModify), "BYO-0001");

        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        Assert.Equal("BYO-0001", role.CreatedBy);
        Assert.NotEqual(default, role.CreatedDate);
        Assert.Null(role.ModifiedBy);
        Assert.Null(role.ModifiedDate);

        role.Description = "Updated";
        await db.SaveChangesAsync();

        Assert.Equal("BYO-0001", role.ModifiedBy);
        Assert.NotNull(role.ModifiedDate);
    }

    [Fact]
    public async Task AuthLogin_IncludesParentMenu_WhenOnlyChildMenuGranted()
    {
        await using var db = CreateInMemoryContext(nameof(AuthLogin_IncludesParentMenu_WhenOnlyChildMenuGranted));

        var parent = new Menu { Key = "online-branding", Label = "Online Branding", SortOrder = 1 };
        db.Menus.Add(parent);
        await db.SaveChangesAsync();

        var child = new Menu { Key = "content", Label = "Content Management", Route = "/content", ParentId = parent.Id, SortOrder = 1 };
        var usersMenu = new Menu { Key = "users", Label = "User Management", Route = "/settings/users", SortOrder = 2 };
        db.Menus.AddRange(child, usersMenu);
        await db.SaveChangesAsync();

        var role = new Role
        {
            RoleCode = "RL-ID0002",
            Name = "Content Only",
            Status = "Active",
            RoleMenuPermissions = new List<RoleMenuPermission> { new() { MenuId = child.Id } }
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var user = new User
        {
            UserCode = "BYO-0002",
            FullName = "Content Editor",
            Email = "editor@byotracker.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass@123"),
            RoleId = role.Id,
            Status = "Active"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var controller = new AuthController(db, CreateTestConfig());
        var result = await controller.Login(new LoginRequest("BYO-0002", "Pass@123"));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<LoginResponse>(ok.Value);
        Assert.Single(response.AllowedMenus);
        Assert.Equal("online-branding", response.AllowedMenus[0].Key);
        Assert.Single(response.AllowedMenus[0].Children);
        Assert.Equal("content", response.AllowedMenus[0].Children[0].Key);
    }

    [Fact]
    public async Task AuthLogin_RejectsInactiveUser()
    {
        await using var db = CreateInMemoryContext(nameof(AuthLogin_RejectsInactiveUser));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        db.Users.Add(new User
        {
            UserCode = "BYO-0003",
            FullName = "Inactive User",
            Email = "inactive@byotracker.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass@123"),
            RoleId = role.Id,
            Status = "Inactive"
        });
        await db.SaveChangesAsync();

        var controller = new AuthController(db, CreateTestConfig());
        var result = await controller.Login(new LoginRequest("BYO-0003", "Pass@123"));

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task DeleteRole_BlocksWhenAssignedToUser_AndHardDeletesWhenUnused()
    {
        await using var db = CreateInMemoryContext(nameof(DeleteRole_BlocksWhenAssignedToUser_AndHardDeletesWhenUnused));
        var role = new Role { RoleCode = "RL-ID0001", Name = "Tester", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var user = new User
        {
            UserCode = "BYO-0001",
            FullName = "Test User",
            Email = "test@byotracker.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass@123"),
            RoleId = role.Id,
            Status = "Active"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var rolesController = new RolesController(db, new CodeGeneratorService(db));
        var blocked = await rolesController.DeleteRole(role.Id);
        Assert.IsType<BadRequestObjectResult>(blocked);

        // Hard delete user first, then hard delete role
        db.Users.Remove(user);
        await db.SaveChangesAsync();

        var deleted = await rolesController.DeleteRole(role.Id);
        Assert.IsType<NoContentResult>(deleted);
        Assert.Empty(await db.Roles.ToListAsync());
    }

    [Fact]
    public async Task ResetPassword_ValidatesCurrentPasswordAndUpdatesHash()
    {
        await using var db = CreateInMemoryContext(nameof(ResetPassword_ValidatesCurrentPasswordAndUpdatesHash), "BYO-0001");
        var role = new Role { RoleCode = "RL-ID0001", Name = "Admin", Status = "Active" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var user = new User
        {
            UserCode = "BYO-0001",
            FullName = "Admin",
            Email = "admin@byotracker.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("OldPass@123"),
            RoleId = role.Id,
            Status = "Active"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var controller = new AuthController(db, CreateTestConfig())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("userCode", "BYO-0001")
                    }, "TestAuth"))
                }
            }
        };

        var wrong = await controller.ResetPassword(new ResetPasswordRequest("WrongPass", "NewPass@123"));
        Assert.IsType<BadRequestObjectResult>(wrong);

        var ok = await controller.ResetPassword(new ResetPasswordRequest("OldPass@123", "NewPass@123"));
        Assert.IsType<OkObjectResult>(ok);

        var updatedUser = await db.Users.FirstAsync(u => u.UserCode == "BYO-0001");
        Assert.True(BCrypt.Net.BCrypt.Verify("NewPass@123", updatedUser.PasswordHash));
        Assert.Equal("BYO-0001", updatedUser.ModifiedBy);
        Assert.NotNull(updatedUser.ModifiedDate);
    }
}
