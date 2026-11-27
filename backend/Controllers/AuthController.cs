using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using JwtClaim = System.Security.Claims.Claim;
using FindIt.Api.Data;
using FindIt.Api.Models;
using FindIt.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FindIt.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(FindItDbContext db, IConfiguration config, IActivityLogService log) : ControllerBase
{
    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password) ||
            request.Password.Length < 8)
        {
            return BadRequest(new { message = "Provide your name, email, and a password with at least 8 characters." });
        }

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Email == email))
            return Conflict(new { message = "Email is already registered." });

        var user = new AppUser
        {
            FullName = request.FullName.Trim(),
            Email = email,
            Role = "Student",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await log.LogAsync(user.Id, email, "Register", "User", user.Id, "Student registration");
        return Ok(CreateToken(user));
    }

    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { message = "Email and password are required." });

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Invalid email or password." });

        if (!user.IsActive)
            return Unauthorized(new { message = "This account has been suspended." });

        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await log.LogAsync(user.Id, email, "Login", "User", user.Id, "");
        return Ok(CreateToken(user));
    }

    [HttpGet("me")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Me()
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        return Ok(new { user.Id, user.FullName, user.Email, user.Role, user.IsActive, user.CreatedAt });
    }

    private object CreateToken(AppUser user)
    {
        var keyText = config["Jwt:Key"] ?? throw new InvalidOperationException("JWT key is not configured.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new JwtClaim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new JwtClaim(ClaimTypes.Name, user.FullName),
            new JwtClaim(ClaimTypes.Email, user.Email),
            new JwtClaim(ClaimTypes.Role, user.Role)
        };
        var token = new JwtSecurityToken(
            config["Jwt:Issuer"] ?? "FindIt",
            config["Jwt:Audience"] ?? "FindItUsers",
            claims,
            expires: DateTime.UtcNow.AddHours(12),
            signingCredentials: credentials);
        return new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            user = new { user.Id, user.FullName, user.Email, user.Role }
        };
    }
}

public record LoginRequest(string Email, string Password);
public record RegisterRequest(string FullName, string Email, string Password);
