using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/files")]
public sealed class FilesController(IFileService files) : ControllerBase
{
    [HttpGet("{key:guid}")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [EnableRateLimiting(SecurityHardening.PublicRead)]
    public async Task<IActionResult> Get(Guid key, CancellationToken ct)
    {
        var file = await files.GetAsync(key, ct);
        if (file is null) return NotFound();
        if (file.ContentBase64.Length == 0
            && file.ExternalUrl.Length > 0)
            return Redirect(file.ExternalUrl);
        var bytes = Convert.FromBase64String(file.ContentBase64);
        return File(bytes, file.MimeType);
    }
}
