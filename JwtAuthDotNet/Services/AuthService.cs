using System.Security.Cryptography;
using System.Text;
using JwtAuthDotNet.Data;
using JwtAuthDotNet.Entities;
using JwtAuthDotNet.Models;
using JwtAuthDotNet.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JwtAuthDotNet.Services;

public class AuthService(
    AppDbContext context, 
    ITokenService tokenService,
    IPasswordHasher<User> passwordHasher,
    IOptions<JwtOptions> jwtOptions
) : IAuthService
{
    private readonly JwtOptions _jwt = jwtOptions.Value;
    
    public async Task<User?> RegisterAsync(UserDto request)
    {
        if (await context.Users.AnyAsync(u => u.Username == request.Username))
        {
            return null;
        }

        var user = new User();
        
        user.Username = request.Username;
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        context.Users.Add(user);
        await context.SaveChangesAsync();
        
        return user;
    }

    public async Task<TokenResponseDto?> LoginAsync(UserDto request)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
        
        if (user is null) return null;

        if (passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return await CreateTokensResponse(user);
    }

    public async Task<TokenResponseDto?> RefreshTokenAsync(RefreshTokenRequestDto request)
    {
        var user = await ValidateRefreshToken(request.UserId, request.RefreshToken);

        if (user is null) return null;

        return await CreateTokensResponse(user);
    }

    private async Task<User?> ValidateRefreshToken(Guid userId, string refreshToken)
    {
        var user = await context.Users.FindAsync(userId);
        if (user is null || user.RefreshTokenExpiryTime <= DateTime.UtcNow)
        {
            return null;
        }

        var incomingHash = tokenService.HashRefreshToken(refreshToken);
        var storedHash = Encoding.UTF8.GetBytes(user.RefreshToken);
        var incomingBytes = Encoding.UTF8.GetBytes(incomingHash);

        if (!CryptographicOperations.FixedTimeEquals(storedHash, incomingBytes))
        {
            return null;
        }

        return user;
    }

    private async Task<TokenResponseDto> CreateTokensResponse(User user)
    {
        return new TokenResponseDto
        {
            AccessToken = tokenService.CreateAccessToken(user),
            RefreshToken = await CreateAndStoreRefreshToken(user)
        };
    }

    private async Task<string> CreateAndStoreRefreshToken(User user)
    {
        var refreshToken = tokenService.CreateRefreshToken();
        user.RefreshToken = tokenService.HashRefreshToken(refreshToken);
        user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays);
        
        await context.SaveChangesAsync();

        return refreshToken;
    }
}