using API.Guests;
using API.RateLimiting;
using Application.Guests.Command;
using Application.Guests.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/guest")]
public class GuestSessionController : BaseApiController
{
    private readonly CreateSession _createGuestSession;
    private readonly UpdateProfile _updateProfile;
    private readonly AttestAge _attestAge;
    private readonly Logout _logout;

    public GuestSessionController(
        CreateSession createGuestSession,
        UpdateProfile updateProfile,
        AttestAge attestAge,
        Logout logout
    )
    {
        _createGuestSession = createGuestSession;
        _updateProfile = updateProfile;
        _attestAge = attestAge;
        _logout = logout;
    }

    [HttpGet("csrf")]
    [EnableRateLimiting(ApiRateLimiting.GuestCsrfPolicy)]
    public ActionResult<GuestCsrfToken> GetCsrf()
    {
        return Ok(new GuestCsrfToken(GuestCsrf.Issue(HttpContext)));
    }

    [HttpGet("session")]
    public ActionResult<GuestProfile> GetCurrent()
    {
        var profile = GuestSessionContext.GetProfile(HttpContext);
        if (profile is null)
        {
            throw new GuestSessionInactiveException();
        }

        return Ok(profile);
    }

    [HttpPost("create-session")]
    [EnableRateLimiting(ApiRateLimiting.GuestCreatePolicy)]
    public async Task<ActionResult<GuestProfile>> CreateSession(CancellationToken cancellationToken)
    {
        var issued = await _createGuestSession.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );

        if (issued.RawToken is not null)
        {
            GuestSessionCookie.Write(HttpContext, issued.RawToken);
        }

        return Ok(issued.Guest);
    }

    [HttpPatch("update-profile")]
    [EnableRateLimiting(ApiRateLimiting.GuestWritePolicy)]
    public async Task<ActionResult<GuestProfile>> UpdateProfile(
        [FromBody] GuestProfileUpdate update,
        CancellationToken token
    )
    {
        var profile = await _updateProfile.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            update,
            token
        );
        return Ok(profile);
    }

    [HttpPost("attest-age")]
    [EnableRateLimiting(ApiRateLimiting.GuestWritePolicy)]
    public async Task<ActionResult<GuestProfile>> AttestAge(CancellationToken cancellationToken)
    {
        var profile = await _attestAge.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(profile);
    }

    [HttpPost("logout")]
    [EnableRateLimiting(ApiRateLimiting.GuestWritePolicy)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _logout.ExecuteAsync(GuestSessionContext.GetToken(HttpContext), cancellationToken);
        GuestSessionCookie.Clear(HttpContext);
        return NoContent();
    }
}
