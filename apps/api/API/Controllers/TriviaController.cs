using API.Guests;
using API.RateLimiting;
using Application.Activities.Core;
using Application.Activities.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/trivia")]
public class TriviaController : BaseApiController
{
    private readonly GetTriviaCategories _categories;

    public TriviaController(GetTriviaCategories categories)
    {
        _categories = categories;
    }

    [HttpGet("categories")]
    [EnableRateLimiting(ApiRateLimiting.ActivityPolicy)]
    public async Task<ActionResult<IReadOnlyList<TriviaCategoryView>>> Categories(
        CancellationToken cancellationToken
    )
    {
        var categories = await _categories.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(categories);
    }
}
