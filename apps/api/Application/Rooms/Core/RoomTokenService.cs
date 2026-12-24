using System.Security.Cryptography;
using System.Text;

namespace Application.Rooms.Core;

public sealed class RoomTokenService : IRoomTokenService
{
    public string CreatePublicId()
    {
        return $"rm_{Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant()}";
    }

    public string CreateInvitationToken()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    }

    public string HashToken(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
