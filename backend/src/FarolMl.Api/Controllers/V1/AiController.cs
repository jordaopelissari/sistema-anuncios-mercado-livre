using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FarolMl.Domain;
using FarolMl.Api.Middlewares;
using FarolMl.Domain.Interfaces;

namespace FarolMl.Api.Controllers.V1;

[ApiController]
[Route("api/v1/ai")]
public sealed class AiController(
    ICatalogAiService ai, IPermissionService permissions) : ControllerBase
{

    [HttpPost("identify")]
    public async Task<ActionResult<IdentifyResponseDto>> Identify(
        [FromBody] JsonElement body, CancellationToken ct)
    {
        var photoKey = ControllerUtil.Str(body, "foto_key");
        var sku = ControllerUtil.Str(body, "sku");
        var storeId = ControllerUtil.Guid(body, "store_id");
        var username = ControllerUtil.Username(User);
        if (photoKey.Length > 0 && storeId != Guid.Empty
            && username.Length > 0
            && !ControllerUtil.IsPlatformAdmin(User))
        {
            var caller = await permissions.GetPermissionAsync(
                storeId, username, ct);
            if (caller is null || !caller.CanUseAiPhoto)
                return StatusCode(403, new
                {
                    error = "O cadastro por foto com IA entra no plano Completo — suba de plano para usar.",
                    code = "plan_required",
                });
        }
        var result = await ai.IdentifyAsync(photoKey, sku);
        return new IdentifyResponseDto(
            result.Title, result.Confidence, result.NeedsSecondOpinion,
            result.PartNumber, result.Oem, result.Note);
    }
}
