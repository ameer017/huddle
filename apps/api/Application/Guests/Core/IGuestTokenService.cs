namespace Application.Guests.Core;

public interface IGuestTokenService
{
    string CreateToken();

    string HashToken(string rawToken);

    string CreatePublicId();
}
