using AutoMapper;
using MpIa.Domain;
using MpIa.Repository;
using Microsoft.Extensions.Configuration;

namespace MpIa.Service;

/// <summary>Lojas e banner (admin da plataforma e super usuário).</summary>
public sealed class LojaService(
    ILojaRepository lojas,
    IUsuarioRepository usuarios,
    IArquivoRepository arquivos,
    IMapper mapper,
    IConfiguration config,
    KeycloakProvisioningService keycloak,
    CacheService cache)
{
    private int ComprimentoSenhaGerada => config.GetValue("Senhas:ComprimentoGerada", 3);

    public Task<IReadOnlyList<LojaDto>> ListarAsync(CancellationToken ct = default) =>
        cache.ObterOuCriarAsync(CacheService.ChaveLojas, async () =>
        {
            var rows = await lojas.ListarAsync(ct);
            return mapper.Map<IReadOnlyList<LojaDto>>(rows);
        }, TimeSpan.FromMinutes(10), ct);

    public async Task<Loja> ObterAsync(string lojaId, CancellationToken ct = default) =>
        await lojas.ObterAsync(lojaId, ct)
        ?? throw new AppException($"Loja '{lojaId}' não encontrada.");

    public async Task<BannerDto> ObterBannerAsync(string lojaId, CancellationToken ct = default)
    {
        var banner = await cache.ObterAsync<BannerDto>(CacheService.ChaveBanner(lojaId), ct);
        if (banner is not null) return banner;
        var l = await ObterAsync(lojaId, ct);
        banner = new BannerDto(
            l.Id, l.Nome, l.Tagline, l.Tema, l.Logo,
            l.LogoPersonalizadoKey is null ? null : "/api/arquivos/" + l.LogoPersonalizadoKey);
        await cache.GravarAsync(CacheService.ChaveBanner(lojaId), banner, TimeSpan.FromMinutes(10), ct);
        return banner;
    }

    public async Task AtualizarBannerAsync(string lojaId, UpdateBannerDto dto, CancellationToken ct = default)
    {
        var l = await ObterAsync(lojaId, ct);
        l.Nome = dto.StoreName;
        l.Tagline = dto.Tagline;
        l.Tema = dto.Theme;
        l.Logo = dto.Logo;
        l.AtualizadoEm = DateTime.UtcNow;
        await lojas.AtualizarAsync(l, ct);
        await InvalidarLojaAsync(lojaId, ct);
    }

    // O front MANDA o arquivo para o backend validar; quem devolve a imagem
    // ao site é o backend (GET /api/arquivos/...). O front nunca grava arquivo.
    public async Task UploadLogoAsync(string lojaId, UploadLogoDto dto, CancellationToken ct = default)
    {
        var l = await ObterAsync(lojaId, ct);
        if (!dto.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new AppException("O logo precisa ser uma imagem.");
        _ = Convert.FromBase64String(dto.DataBase64); // valida o conteúdo
        var key = $"logos/{l.Id}";
        await arquivos.SalvarAsync(new Arquivo
        {
            Key = key,
            MimeType = dto.MimeType,
            ConteudoBase64 = dto.DataBase64,
            AtualizadoEm = DateTime.UtcNow,
        }, ct);
        l.Logo = "personalizado";
        l.LogoPersonalizadoKey = key;
        l.AtualizadoEm = DateTime.UtcNow;
        await lojas.AtualizarAsync(l, ct);
        await InvalidarLojaAsync(lojaId, ct);
    }

    // ── super usuário da loja (admin cadastra/troca; nunca busca) ────────────
    public async Task<SaveManagerResponseDto> SalvarGestorAsync(
        string lojaId, string username, string email, CancellationToken ct = default)
    {
        var l = await ObterAsync(lojaId, ct);
        username = username.Trim().ToLowerInvariant();
        email = email.Trim();
        if (!email.Contains('@'))
            throw new AppException("Digite um e-mail válido para o super usuário.");
        var jaEra = l.SuperUsuarioUsername == username && l.SuperUsuarioEmail is not null;
        l.SuperUsuarioUsername = username;
        l.SuperUsuarioEmail = email;
        l.SuperUsuarioDesativado = false;
        l.AtualizadoEm = DateTime.UtcNow;
        await lojas.AtualizarAsync(l, ct);

        // O super usuário ganha a linha de liberações (tudo) e a credencial.
        var liberacoes = await usuarios.ListarLiberacoesAsync(l.Id, ct);
        var lib = liberacoes.FirstOrDefault(u => u.Username == username)
            ?? new LiberacaoUsuario { LojaId = l.Id, Username = username };
        lib.Email = email;
        RegrasDominio.DarTodasLiberacoes(lib);
        await usuarios.SalvarLiberacaoAsync(lib, ct);

        string? senhaGerada = null;
        var cred = await usuarios.ObterCredencialAsync(username, ct);
        if (!jaEra || cred is null)
            senhaGerada = await GerarNovaSenhaAsync(username, l.Id, "comum", ct);

        // O usuário também precisa existir no Keycloak (é ele quem faz o
        // login). Se o provisionamento falhar, a resposta avisa — o admin
        // cria o usuário no console do Keycloak com a senha gerada.
        var provisionado = senhaGerada is null || await keycloak.CriarUsuarioAsync(
            username, email, senhaGerada, "comum", l.Id, ct);

        await InvalidarLojaAsync(lojaId, ct);
        return new SaveManagerResponseDto(true, username, email, true, senhaGerada, provisionado);
    }

    public async Task<(int WipedUsers, string SenhaGerada, bool KeycloakProvisioned)> TrocarGestorAsync(
        string lojaId, string novoUsername, CancellationToken ct = default)
    {
        var l = await ObterAsync(lojaId, ct);
        novoUsername = novoUsername.Trim().ToLowerInvariant();
        // Trocar o super usuário apaga os usuários comuns da loja (regra do MVP).
        var antigos = await usuarios.ListarLiberacoesAsync(l.Id, ct);
        await lojas.ApagarLiberacoesAsync(l.Id, ct);
        var emailAntigo = l.SuperUsuarioEmail;
        l.SuperUsuarioUsername = novoUsername;
        l.SuperUsuarioDesativado = false;
        l.AtualizadoEm = DateTime.UtcNow;
        await lojas.AtualizarAsync(l, ct);

        var lib = new LiberacaoUsuario
            { LojaId = l.Id, Username = novoUsername, Email = emailAntigo };
        RegrasDominio.DarTodasLiberacoes(lib);
        await usuarios.SalvarLiberacaoAsync(lib, ct);
        var senha = await GerarNovaSenhaAsync(novoUsername, l.Id, "comum", ct);
        var provisionado = await keycloak.CriarUsuarioAsync(
            novoUsername, emailAntigo ?? "", senha, "comum", l.Id, ct);
        await InvalidarLojaAsync(lojaId, ct);
        return (antigos.Count, senha, provisionado);
    }

    public async Task SetAtivaAsync(string lojaId, bool ativa, string? motivo, CancellationToken ct = default)
    {
        var l = await ObterAsync(lojaId, ct);
        l.Ativa = ativa;
        l.MotivoInativa = ativa ? null : motivo;
        l.AtualizadoEm = DateTime.UtcNow;
        await lojas.AtualizarAsync(l, ct);
        await InvalidarLojaAsync(lojaId, ct);
    }

    public async Task SetGestorDesativadoAsync(string lojaId, bool desativado, CancellationToken ct = default)
    {
        var l = await ObterAsync(lojaId, ct);
        // O super usuário nunca é excluído: só o ACESSO dele à loja é desativado.
        l.SuperUsuarioDesativado = desativado;
        l.AtualizadoEm = DateTime.UtcNow;
        await lojas.AtualizarAsync(l, ct);
        await InvalidarLojaAsync(lojaId, ct);
    }

    /// <summary>
    /// Troca o hash da credencial do usuário e devolve a senha em texto —
    /// ela só existe nesta resposta (avisar "anote agora"). Nada é enviado
    /// por e-mail pelo painel: o e-mail de senha é o do Keycloak.
    /// Sem credencial ainda, cria uma nova.
    /// </summary>
    public async Task<string> GerarNovaSenhaAsync(
        string username, string? lojaId, string papel, CancellationToken ct = default)
    {
        var senha = SenhaService.GerarSenha(ComprimentoSenhaGerada);
        var cred = await usuarios.ObterCredencialAsync(username, ct)
            ?? new Credencial { Username = username, LojaId = lojaId, Papel = papel };
        cred.SenhaHash = SenhaService.Hash(senha);
        cred.AtualizadoEm = DateTime.UtcNow;
        await usuarios.SalvarCredencialAsync(cred, ct);
        return senha;
    }

    private async Task InvalidarLojaAsync(string lojaId, CancellationToken ct)
    {
        await cache.InvalidarAsync(CacheService.ChaveLojas, ct);
        await cache.InvalidarAsync(CacheService.ChaveBanner(lojaId), ct);
    }
}
