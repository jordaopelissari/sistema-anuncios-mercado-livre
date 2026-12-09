using AutoMapper;
using MpIa.Domain;
using MpIa.Repository;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>Usuários/liberações e solicitações de credencial.</summary>
public sealed class UsuarioService(
    IUsuarioRepository usuarios,
    ILojaRepository lojas,
    IMapper mapper,
    IConfiguration config,
    LojaService lojaService,
    KeycloakProvisioningService keycloak)
{
    private const int LimiteUsuariosPorLoja = 10;

    private int ComprimentoSenhaGerada => config.GetValue("Senhas:ComprimentoGerada", 3);

    public async Task<UserPermissionsResponseDto> ListarPermissoesAsync(
        string lojaId, CancellationToken ct = default)
    {
        var rows = await usuarios.ListarLiberacoesAsync(lojaId, ct);
        return new UserPermissionsResponseDto(
            mapper.Map<IReadOnlyList<UserPermissionsDto>>(rows),
            LimiteUsuariosPorLoja,
            rows.Count);
    }

    public async Task<(string Username, string SenhaGerada, bool KeycloakProvisioned)> CriarUsuarioAsync(
        string lojaId, string username, string email, CancellationToken ct = default)
    {
        username = username.Trim().ToLowerInvariant();
        email = email.Trim();
        if (username.Length < 3)
            throw new AppException("O usuário precisa de pelo menos 3 caracteres.");
        if (!email.Contains('@'))
            throw new AppException("Digite um e-mail válido para o usuário.");
        if (await usuarios.ObterCredencialAsync(username, ct) is not null)
            throw new AppException("Esse usuário já existe.");
        if ((await usuarios.ListarLiberacoesAsync(lojaId, ct)).Count >= LimiteUsuariosPorLoja)
            throw new AppException("Limite de usuários da loja atingido.");

        var lib = new LiberacaoUsuario { LojaId = lojaId, Username = username, Email = email };
        RegrasDominio.DarLiberacoesPadraoNovo(lib);
        await usuarios.SalvarLiberacaoAsync(lib, ct);
        // A senha é GERADA (nunca digitada) e avisada uma única vez, na resposta.
        var senha = await lojaService.GerarNovaSenhaAsync(username, lojaId, "comum", ct);
        var provisionado = await keycloak.CriarUsuarioAsync(username, email, senha, "comum", lojaId, ct);
        return (username, senha, provisionado);
    }

    public async Task AtualizarPermissoesAsync(
        string lojaId, string username, UpdatePermissionsDto dto, CancellationToken ct = default)
    {
        username = username.Trim().ToLowerInvariant();
        var rows = await usuarios.ListarLiberacoesAsync(lojaId, ct);
        var u = rows.FirstOrDefault(x => x.Username == username)
            ?? throw new AppException("Usuário não encontrado nesta loja.");

        if (dto.CreateAds is not null) u.CriarAnuncios = dto.CreateAds.Value;
        if (dto.PublishAds is not null) u.PublicarAnuncios = dto.PublishAds.Value;
        if (dto.ChangePrice is not null) u.AlterarPreco = dto.ChangePrice.Value;
        if (dto.EditIdentity is not null) u.EditarIdentidade = dto.EditIdentity.Value;
        if (dto.EditBanner is not null) u.EditarBanner = dto.EditBanner.Value;
        if (dto.EditMargin is not null) u.EditarMargem = dto.EditMargin.Value;
        if (dto.EditPhotoLimit is not null) u.EditarLimiteFotos = dto.EditPhotoLimit.Value;
        if (dto.EditAiThreshold is not null) u.EditarIndiceIa = dto.EditAiThreshold.Value;
        if (dto.ValidatePrice is not null) u.ValidarPreco = dto.ValidatePrice.Value;
        if (dto.ViewReports is not null) u.VerRelatorios = dto.ViewReports.Value;
        u.AtualizadoEm = DateTime.UtcNow;
        await usuarios.SalvarLiberacaoAsync(u, ct);

        // Cascata: se o SUPER USUÁRIO perdeu uma função, quem ele liberou
        // perde junto (ninguém segura uma liberação que o liberador não tem).
        var loja = await lojas.ObterAsync(lojaId, ct)
            ?? throw new AppException($"Loja '{lojaId}' não encontrada.");
        if (username == loja.SuperUsuarioUsername)
            await usuarios.CascataSuperUsuarioAsync(lojaId, username, ct);
    }

    // ── solicitações de credencial ───────────────────────────────────────────
    public async Task<int> CriarSolicitacaoAsync(
        string lojaId, string username, string tipo, string? novoUsername,
        CancellationToken ct = default)
    {
        var req = new SolicitacaoCredencial
        {
            LojaId = lojaId,
            Username = username,
            Tipo = tipo,
            NovoUsername = novoUsername,
        };
        return await usuarios.CriarSolicitacaoAsync(req, ct);
    }

    public async Task<IReadOnlyList<CredentialRequestDto>> ListarSolicitacoesAsync(
        CancellationToken ct = default)
    {
        var rows = await usuarios.ListarSolicitacoesAsync(ct);
        return mapper.Map<IReadOnlyList<CredentialRequestDto>>(rows);
    }

    public async Task<string?> ResolverSolicitacaoAsync(
        int id, bool aprovar, CancellationToken ct = default)
    {
        var rows = await usuarios.ListarSolicitacoesAsync(ct);
        var req = rows.FirstOrDefault(r => r.Id == id)
            ?? throw new AppException("Solicitação não encontrada.");
        string? novaSenha = null;
        if (aprovar)
        {
            if (req.Tipo == "login" && !string.IsNullOrWhiteSpace(req.NovoUsername))
            {
                await usuarios.RenomearCredencialAsync(req.Username, req.NovoUsername, ct);
                req.Username = req.NovoUsername;
            }
            // Aprovar troca o hash na hora e devolve a senha nova UMA vez.
            novaSenha = await lojaService.GerarNovaSenhaAsync(req.Username, req.LojaId, "comum", ct);
            await keycloak.AtualizarSenhaAsync(req.Username, novaSenha, ct);
            await usuarios.ResolverSolicitacaoAsync(id, "concluida", req.Username, ct);
        }
        else
        {
            await usuarios.ResolverSolicitacaoAsync(id, "recusada", req.Username, ct);
        }
        return novaSenha;
    }
}
