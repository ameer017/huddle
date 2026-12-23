using Application.Guests.Core;

namespace Application.Tests.Guests;

public class GuestTokenServiceTests
{
    [Fact]
    public void HashToken_does_not_return_the_raw_token()
    {
        var tokens = new GuestTokenService();
        var rawToken = tokens.CreateToken();

        var hash = tokens.HashToken(rawToken);

        Assert.NotEqual(rawToken, hash);
        Assert.Equal(64, hash.Length);
    }

    [Fact]
    public void CreatePublicId_is_not_the_session_token()
    {
        var tokens = new GuestTokenService();

        var publicId = tokens.CreatePublicId();
        var rawToken = tokens.CreateToken();

        Assert.StartsWith("gst_", publicId);
        Assert.NotEqual(publicId, rawToken);
    }
}
