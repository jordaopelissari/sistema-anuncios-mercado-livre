using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MpIa.Service;

namespace MpIa.Api.Api.Controllers;

/// <summary>Lojas, banner e super usuário de controle.</summary>
[ApiController]
[Route("api/lojas")]
public sealed class LojasController(LojaService servico) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<object>> Listar(CancellationToken ct)
    {
        var lojas = await servico.ListarAsync(ct);
        return Ok(new { stores = lojas });
    }

    [HttpGet("{id}/banner")]
    public async Task<ActionResult<object>> ObterBanner(string id, CancellationToken ct)
    {
        var banner = await servico.ObterBannerAsync(id, ct);
        return Ok(new { banner });
    }

    [HttpPut("{id}/banner")]
    public async Task<ActionResult<object>> AtualizarBanner(
        string id, [FromBody] UpdateBannerDto dto, CancellationToken ct)
    {
        await servico.AtualizarBannerAsync(id, dto, ct);
        return Ok(new { ok = true });
    }

    /// <summary>
    /// O front MANDA o logo para o backend validar; quem devolve a imagem
    /// ao site é o backend (GET /api/arquivos/...). O front nunca grava.
    /// </summary>
    [HttpPost("{id}/logo")]
    public async Task<ActionResult<object>> UploadLogo(
        string id, [FromBody] UploadLogoDto dto, CancellationToken ct)
    {
        await servico.UploadLogoAsync(id, dto, ct);
        return Ok(new { ok = true });
    }

    /// <summary>
    /// Cadastra (ou atualiza) o super usuário de controle da loja. A senha
    /// é GERADA e devolvida uma única vez em senha_gerada; o usuário
    /// também é criado no Keycloak (keycloak_provisioned diz se deu certo).
    /// </summary>
    [HttpPost("{id}/gestor")]
    public async Task<SaveManagerResponseDto> SalvarGestor(
        string id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var username = ControllerUtil.Str(corpo, "username")
            ?? throw new AppException("Campo 'username' é obrigatório.");
        var email = ControllerUtil.Str(corpo, "email")
            ?? throw new AppException("Campo 'email' é obrigatório.");
        return await servico.SalvarGestorAsync(id, username, email, ct);
    }

    /// <summary>Trocar o super usuário apaga os usuários comuns da loja (regra do MVP).</summary>
    [HttpPost("{id}/gestor/trocar")]
    public async Task<ActionResult<object>> TrocarGestor(
        string id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var novo = ControllerUtil.Str(corpo, "new_manager_username")
            ?? throw new AppException("Campo 'newManagerUsername' é obrigatório.");
        var (wiped, senha, provisionado) = await servico.TrocarGestorAsync(id, novo, ct);
        return Ok(new
        {
            ok = true,
            wiped_users = wiped,
            senha_gerada = senha,
            keycloak_provisioned = provisionado,
        });
    }

    [HttpPatch("{id}/ativa")]
    public async Task<ActionResult<object>> SetAtiva(
        string id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var ativa = ControllerUtil.Bool(corpo, "active") ?? true;
        await servico.SetAtivaAsync(id, ativa, ControllerUtil.Str(corpo, "reason"), ct);
        return Ok(new { ok = true });
    }

    /// <summary>O super usuário nunca é excluído: só o ACESSO dele à loja é desativado.</summary>
    [HttpPatch("{id}/gestor/acesso")]
    public async Task<ActionResult<object>> SetGestorDesativado(
        string id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var desativado = ControllerUtil.Bool(corpo, "disabled") ?? false;
        await servico.SetGestorDesativadoAsync(id, desativado, ct);
        return Ok(new { ok = true });
    }
}

/// <summary>Usuários/liberações de uma loja e solicitações de credencial.</summary>
[ApiController]
public sealed class UsuariosController(UsuarioService servico) : ControllerBase
{
    [HttpGet("api/lojas/{lojaId}/usuarios")]
    public async Task<UserPermissionsResponseDto> ListarPermissoes(
        string lojaId, CancellationToken ct) =>
        await servico.ListarPermissoesAsync(lojaId, ct);

    [HttpPost("api/lojas/{lojaId}/usuarios")]
    public async Task<ActionResult<object>> CriarUsuario(
        string lojaId, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var username = ControllerUtil.Str(corpo, "username")
            ?? throw new AppException("Campo 'username' é obrigatório.");
        var email = ControllerUtil.Str(corpo, "email")
            ?? throw new AppException("Campo 'email' é obrigatório.");
        var (user, senha, provisionado) = await servico.CriarUsuarioAsync(lojaId, username, email, ct);
        return Ok(new
        {
            ok = true,
            username = user,
            senha_gerada = senha,
            keycloak_provisioned = provisionado,
        });
    }

    [HttpPatch("api/lojas/{lojaId}/usuarios/{username}/permissoes")]
    public async Task<ActionResult<object>> AtualizarPermissoes(
        string lojaId, string username, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var dto = new UpdatePermissionsDto
        {
            CreateAds = ControllerUtil.Bool(corpo, "create_ads"),
            PublishAds = ControllerUtil.Bool(corpo, "publish_ads"),
            ChangePrice = ControllerUtil.Bool(corpo, "change_price"),
            EditIdentity = ControllerUtil.Bool(corpo, "edit_identity"),
            EditBanner = ControllerUtil.Bool(corpo, "edit_banner"),
            EditMargin = ControllerUtil.Bool(corpo, "edit_margin"),
            EditPhotoLimit = ControllerUtil.Bool(corpo, "edit_photo_limit"),
            EditAiThreshold = ControllerUtil.Bool(corpo, "edit_ai_threshold"),
            ValidatePrice = ControllerUtil.Bool(corpo, "validate_price"),
            ViewReports = ControllerUtil.Bool(corpo, "view_reports"),
        };
        await servico.AtualizarPermissoesAsync(lojaId, username, dto, ct);
        return Ok(new { ok = true });
    }

    [HttpGet("api/credenciais/solicitacoes")]
    public async Task<ActionResult<object>> ListarSolicitacoes(CancellationToken ct)
    {
        var reqs = await servico.ListarSolicitacoesAsync(ct);
        return Ok(new { requests = reqs });
    }

    [HttpPost("api/credenciais/solicitacoes")]
    public async Task<ActionResult<object>> CriarSolicitacao(
        [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var lojaId = ControllerUtil.Str(corpo, "store_id")
            ?? throw new AppException("Campo 'storeId' é obrigatório.");
        var username = User.FindFirst("preferred_username")?.Value
            ?? User.Identity?.Name
            ?? ControllerUtil.Str(corpo, "username") ?? "";
        var tipo = ControllerUtil.Str(corpo, "kind")
            ?? throw new AppException("Campo 'kind' é obrigatório.");
        var id = await servico.CriarSolicitacaoAsync(
            lojaId, username, tipo, ControllerUtil.Str(corpo, "new_username"), ct);
        return Ok(new { ok = true, id });
    }

    [HttpPost("api/credenciais/solicitacoes/{id:int}/resolver")]
    public async Task<ActionResult<object>> ResolverSolicitacao(
        int id, [FromBody] JsonElement corpo, CancellationToken ct)
    {
        var aprovar = ControllerUtil.Bool(corpo, "approve") ?? false;
        var novaSenha = await servico.ResolverSolicitacaoAsync(id, aprovar, ct);
        return Ok(new { ok = true, nova_senha = novaSenha });
    }
}
