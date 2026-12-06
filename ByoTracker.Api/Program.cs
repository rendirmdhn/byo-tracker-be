using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using ByoTracker.Api.Data;
using ByoTracker.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services ----------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();

// EF Core + SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Menu:dashboard", p => p.RequireClaim("menu", "dashboard"));
    options.AddPolicy("Menu:events", p => p.RequireClaim("menu", "events"));
    options.AddPolicy("Menu:content", p => p.RequireClaim("menu", "content"));
    options.AddPolicy("Menu:contacts", p => p.RequireClaim("menu", "contacts"));
    options.AddPolicy("Menu:users", p => p.RequireClaim("menu", "users"));
    options.AddPolicy("Menu:roles", p => p.RequireClaim("menu", "roles"));
});

// Application Services
builder.Services.AddSingleton<IOpaqueIdService, OpaqueIdService>();
builder.Services.AddSingleton<IAirportLookupService, AirportLookupService>();
builder.Services.AddScoped<CodeGeneratorService>();
builder.Services.AddScoped<IIdentityDocumentStorageService, IdentityDocumentStorageService>();
builder.Services.AddScoped<ITaskDocumentStorageService, TaskDocumentStorageService>();
builder.Services.AddHttpClient<IGoogleCalendarService, GoogleCalendarService>();

// CORS – allow React dev server
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactDev", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// ---------- Auto-migrate & seed ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

// ---------- Middleware Pipeline ----------
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowReactDev");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
