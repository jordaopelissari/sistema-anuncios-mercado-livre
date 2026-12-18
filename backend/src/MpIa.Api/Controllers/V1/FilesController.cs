using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MpIa.Domain;
using MpIa.Api.Middlewares;
using MpIa.Domain.Interfaces;

namespace MpIa.Api.Controllers.V1;

[ApiController]
[Route("api/v1/files")]
public sealed class FilesController(IFileService files) : ControllerBase
{
    [HttpGet("{**key}")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public async Task<IActionResult> Get(string key, CancellationToken ct)
    {
        var file = await files.GetAsync(key, ct);
        if (file is null) return NotFound();
        var bytes = Convert.FromBase64String(file.ContentBase64);
        return File(bytes, file.MimeType);
    }
}
