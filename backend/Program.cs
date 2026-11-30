using System.Text;
using System.Threading.RateLimiting;
using FindIt.Api.Data;
using FindIt.Api.Models;
using FindIt.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Controllers & JSON
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;

        options.JsonSerializerOptions.ReferenceHandler =
            System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;

        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()
        );
    });

// JWT
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key must be configured (min 32 characters).");
if (jwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "FindIt",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "FindItUsers",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "FindIt API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// Database
builder.Services.AddDbContext<FindItDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Services
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<IImageService, ImageService>();

// CORS
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173", "http://localhost:4173" };
builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()));

// Rate limiting for auth endpoints
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 20;
        opt.QueueLimit = 0;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// Health checks
builder.Services.AddHealthChecks();

var app = builder.Build();

// Pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler("/api/v1/error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // for local image serving if configured
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/v1/health", () => Results.Ok(new { status = "ok", time = DateTime.UtcNow }));
app.MapHealthChecks("/health");
app.MapControllers();

// Seed data (safe, non-destructive)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FindItDbContext>();
    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        // Use EnsureCreated for bootstrap. For production, generate and apply EF migrations:
        //   dotnet ef migrations add InitialCreate
        //   dotnet ef database update
        await db.Database.EnsureCreatedAsync();

        // Seed admin
        var adminEmail = (config["Admin:Email"] ?? "admin@findit.local").ToLowerInvariant();
        var adminPassword = config["Admin:Password"] ?? "ChangeThisAdminPassword!";
        if (!await db.Users.AnyAsync(x => x.Email == adminEmail))
        {
            db.Users.Add(new AppUser
            {
                FullName = "FindIt Administrator",
                Email = adminEmail,
                Role = "Admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                IsActive = true
            });
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded administrator account.");
        }
// One-time admin password reset
if (config.GetValue<bool>("Admin:ResetPassword"))
{
    var existingAdmin = await db.Users
        .FirstOrDefaultAsync(x => x.Email == adminEmail);

    if (existingAdmin != null)
    {
        existingAdmin.PasswordHash =
            BCrypt.Net.BCrypt.HashPassword(adminPassword);

        existingAdmin.Role = "Admin";
        existingAdmin.IsActive = true;

        await db.SaveChangesAsync();

        logger.LogInformation("Administrator password reset successfully.");
    }
    else
    {
        logger.LogWarning("Admin account not found. Password was not reset.");
    }
}
        // Seed categories
        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(
                new Category { Name = "Electronics" },
                new Category { Name = "Bags" },
                new Category { Name = "Clothing" },
                new Category { Name = "Accessories" },
                new Category { Name = "Documents" },
                new Category { Name = "Keys" },
                new Category { Name = "Other" }
            );
            await db.SaveChangesAsync();
        }

        // Seed sample campus locations (generic university campus)
        if (!await db.CampusLocations.AnyAsync())
        {
            db.CampusLocations.AddRange(
                new CampusLocation { Name = "Main Library", Building = "Library", Latitude = 37.4275, Longitude = -122.1697, Description = "Central campus library" },
                new CampusLocation { Name = "Student Union", Building = "Union", Latitude = 37.4250, Longitude = -122.1705, Description = "Student activities center" },
                new CampusLocation { Name = "Science Building", Building = "Science Hall", Latitude = 37.4280, Longitude = -122.1710 },
                new CampusLocation { Name = "Gymnasium", Building = "Sports Complex", Latitude = 37.4240, Longitude = -122.1680 },
                new CampusLocation { Name = "Cafeteria", Building = "Dining Hall", Latitude = 37.4265, Longitude = -122.1690 },
                new CampusLocation { Name = "Parking Lot A", Building = "Parking", Latitude = 37.4235, Longitude = -122.1720 }
            );
            await db.SaveChangesAsync();
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database initialization failed. Ensure PostgreSQL is running and connection string is correct.");
    }
}

app.Run();

public partial class Program { }
