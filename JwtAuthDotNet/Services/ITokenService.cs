using JwtAuthDotNet.Entities;

namespace JwtAuthDotNet.Services;

public interface ITokenService
{
    public string CreateAccessToken(User user);
    public string CreateRefreshToken();
    public string HashRefreshToken(string token);
}