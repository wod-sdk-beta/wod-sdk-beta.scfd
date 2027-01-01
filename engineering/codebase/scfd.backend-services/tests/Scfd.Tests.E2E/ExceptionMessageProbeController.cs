using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.E2E;

/// <summary>Throws with the text a test plants, so the test can look for it in every output of the host.</summary>
[ApiController]
[Route("api/_test/exception-messages")]
public sealed class ExceptionMessageProbeController : ControllerBase
{
    /// <summary>Holds the header that carries the planted text, which no log or span records.</summary>
    public const string PlantedHeader = "X-Planted-Text";

    /// <summary>Throws an exception, and one inside it, that both carry the text.</summary>
    [HttpGet("controller")]
    public IActionResult ThrowFromController([FromHeader(Name = PlantedHeader)] string text)
    {
        throw new InvalidOperationException($"outer {text}", new ArgumentException($"inner {text}"));
    }

    /// <summary>Runs an EF query PostgreSQL rejects with the text in its message.</summary>
    [HttpGet("ef")]
    public async Task<IActionResult> ThrowFromEf([FromHeader(Name = PlantedHeader)] string text, CancellationToken cancellationToken)
    {
        var context = HttpContext.RequestServices.GetRequiredService<ScfdDbContext>();
        var numbers = await context.Database.SqlQuery<int>($"""SELECT CAST({text} AS int) AS "Value" """).ToListAsync(cancellationToken);

        return Ok(numbers);
    }
}
