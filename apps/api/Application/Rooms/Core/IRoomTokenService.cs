namespace Application.Rooms.Core;

public interface IRoomTokenService
{
    string CreatePublicId();

    string CreateInvitationToken();

    string HashToken(string rawToken);
}
