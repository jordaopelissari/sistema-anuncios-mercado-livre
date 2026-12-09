namespace MpIa.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// As entidades do sistema. Multi-empresa: quase tudo pertence a uma Loja
// (Empresa) — anúncios, usuários, liberações e credenciais são POR LOJA.
// Uma loja nunca enxerga os dados de outra: toda consulta filtra por LojaId.
//
// Estas classes são o DOMÍNIO: não sabem nada de banco (nada de Dapper/EF),
// de HTTP ou de JSON. O que trafega na API são DTOs (MpIa.Service/Dtos),
// convertidos pelo AutoMapper — nenhuma entidade sai da camada de serviço.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Uma empresa/loja da plataforma (ex.: União, Istranhu, Veste Bem).</summary>
public class Loja
{
    public string Id { get; set; } = "";                 // "uniao", "istranhu"...
    public string Nome { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string Tema { get; set; } = "preto";          // preto | amarelo | branco
    public string Logo { get; set; } = "exemplo";        // exemplo | personalizado | sem-logo
    public string? LogoPersonalizadoKey { get; set; }    // chave do arquivo no ArquivoService

    // O super usuário DE CONTROLE da loja (quem libera as funções dentro dela).
    public string SuperUsuarioUsername { get; set; } = "";
    public string? SuperUsuarioEmail { get; set; }
    public bool SuperUsuarioDesativado { get; set; }

    public bool Ativa { get; set; } = true;
    public string? MotivoInativa { get; set; }

    // Limites da loja (liberados pelo admin da plataforma ao super usuário).
    public int LimiteFotosPorAnuncio { get; set; } = 50;
    public int LimiteMaximoFotos { get; set; } = 50;     // teto dado pelo admin
    public double IndiceConfiancaIa { get; set; } = 0.65;

    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Usernames registrados na loja. Não é coluna da tabela: vem da
    /// função sp_lojas_listar (array_agg de liberacoes_usuario).
    /// </summary>
    public string[] Membros { get; set; } = [];
}

/// <summary>Um anúncio/produto de uma loja, em algum estágio do funil.</summary>
public class Anuncio
{
    public int Id { get; set; }
    public string LojaId { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string? FotoKey { get; set; }
    public decimal? Preco { get; set; }
    public int? Estoque { get; set; }
    public string? Sku { get; set; }
    public string? CodigoBarras { get; set; }
    public string? PartNumber { get; set; }
    public string? CodigoOem { get; set; }

    /// <summary>Número MLB quando publicado (a publicação em si é simulada no MVP).</summary>
    public string? MlId { get; set; }
    /// <summary>fotos | cadastro | revisao | publicado | pausado | finalizado</summary>
    public string Estagio { get; set; } = "fotos";
    public string? Observacoes { get; set; }

    // Estado da identidade visual NO MOMENTO da publicação — comparado com o
    // estado atual para o backend dizer se o anúncio ficou desatualizado.
    public int? TemplateVersao { get; set; }
    public bool? TemplateAtivo { get; set; }

    /// <summary>Quando o anúncio foi republicado com a identidade então
    /// atual, pela republicação em massa: o registro de que a republicação
    /// aconteceu — os carimbos passam para a versão/estado atuais e este
    /// instante fica como prova, mostrada no cartão. Nulo em anúncios
    /// nunca republicados assim.</summary>
    public DateTime? TemplateRepublicadoEm { get; set; }

    /// <summary>Preço de mercado (comparáveis do ML) p/ análise de preço.</summary>
    public decimal? PrecoMercado { get; set; }
    /// <summary>sincronizado | falhou | null (retorno simulado da publicação).</summary>
    public string? MlSyncStatus { get; set; }
    public string? MlSyncMensagem { get; set; }

    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Validado pelo BANCO (coluna template_outdated das funções
    /// sp_anuncios_*): não é coluna da tabela. Verdadeiro quando uma
    /// publicação viva (publicado/pausado) saiu com uma identidade
    /// (versão ou interruptor) diferente da atual.
    /// </summary>
    public bool TemplateOutdated { get; set; }
}

/// <summary>
/// As liberações (flags) de UM usuário dentro de UMA loja.
/// O admin da plataforma tem tudo; o super usuário da loja só libera
/// para os outros aquilo que ele mesmo tem.
/// </summary>
public class LiberacaoUsuario
{
    public int Id { get; set; }
    public string LojaId { get; set; } = "";
    public string Username { get; set; } = "";
    public string? Email { get; set; }

    public bool CriarAnuncios { get; set; }
    public bool PublicarAnuncios { get; set; }
    public bool AlterarPreco { get; set; }
    public bool EditarIdentidade { get; set; }
    public bool EditarBanner { get; set; }
    public bool EditarMargem { get; set; }
    public bool EditarLimiteFotos { get; set; }
    public bool EditarIndiceIa { get; set; }
    public bool ValidarPreco { get; set; }
    public bool VerRelatorios { get; set; }

    public DateTime? AtualizadoEm { get; set; }
}

/// <summary>
/// A credencial de login de uma pessoa: guarda SÓ o hash da senha.
/// O admin da plataforma tem LojaId = null. Gerar uma senha nova troca o
/// hash na hora (a senha antiga morre) — a senha em texto só aparece UMA
/// vez, na resposta da operação que a gerou.
/// O login PRINCIPAL é o Keycloak (realm MP-IA); esta tabela é a base de
/// usuários do painel e o fallback dev desligado por padrão.
/// </summary>
public class Credencial
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string? LojaId { get; set; }
    public string Papel { get; set; } = "comum";         // admin | comum
    public string SenhaHash { get; set; } = "";
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Pedido de troca de senha/login que o admin aprova ou recusa.</summary>
public class SolicitacaoCredencial
{
    public int Id { get; set; }
    public string LojaId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Tipo { get; set; } = "senha";          // senha | login
    public string? NovoUsername { get; set; }
    public string Status { get; set; } = "aguardando_aprovacao"; // aguardando_aprovacao | concluida | recusada
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Configuração global da plataforma (linha única, Id = 1).</summary>
public class Configuracao
{
    public int Id { get; set; } = 1;
    public string CampoInicialCadastro { get; set; } = "fotos"; // fotos | codigo_barras | sku
    public string Aparencia { get; set; } = "branco";           // branco | preto

    // Identidade visual: UM modelo HTML com {{descricao}} no meio.
    public bool TemplateAtivo { get; set; } = true;
    public string? TemplateHtml { get; set; }
    public int TemplateVersao { get; set; } = 1;

    /// <summary>Taxa % do relatório de vendas (Mercado Pago/margem).</summary>
    public decimal TaxaVendaPercent { get; set; } = 17m;

    /// <summary>Itens por página da lista de cards do painel: 10, 20 ou 50.</summary>
    public int ItensPorPagina { get; set; } = 10;

    /// <summary>Itens por página da lista da Análise de preços: 5, 10 ou 15.</summary>
    public int ItensPorPaginaPrecos { get; set; } = 10;

    /// <summary>Itens por página da lista de Relatórios: 10, 20 ou 50.</summary>
    public int ItensPorPaginaRelatorios { get; set; } = 10;

    /// <summary>Itens por página da fila de republicação: 10, 20 ou 50.</summary>
    public int ItensPorPaginaRepublicacao { get; set; } = 10;

    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Item da base de consulta por SKU/código de barras (lookup simples).</summary>
public class CatalogoConsulta
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string CodigoBarras { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Veiculo { get; set; } = "";
    public string Anos { get; set; } = "";
    public string Lado { get; set; } = "";
    public string Condicao { get; set; } = "";
    public string PartNumber { get; set; } = "";
    public string Oem { get; set; } = "";
    public decimal Preco { get; set; }
    public int Estoque { get; set; }
    public string? FotoKey { get; set; }
}

/// <summary>Arquivo que o BACKEND envia ao front, em base64 no banco:
/// o logo personalizado do banner (logos/...), os logos padrao das lojas
/// (logos-padrao/...) e as FOTOS DE EXEMPLO dos anuncios (fotos/&lt;photo_key&gt;).
/// Nenhuma foto e arquivo binario no repo: o base64 mora no seed.sql e a API
/// serve cada arquivo em GET /api/arquivos/{key} com o MimeType da linha.</summary>
public class Arquivo
{
    public string Key { get; set; } = "";                // ex.: "logos/uniao.png"
    public string MimeType { get; set; } = "application/octet-stream";
    public string ConteudoBase64 { get; set; } = "";
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Regras de domínio que não dependem de banco nem de HTTP.</summary>
public static class RegrasDominio
{
    public static readonly string[] TodosEstagios =
        ["fotos", "cadastro", "revisao", "publicado", "pausado", "finalizado"];

    /// <summary>
    /// Uma publicação viva (publicado/pausado) está com a identidade
    /// desatualizada quando a identidade com que saiu — versão ou
    /// interruptor — difere da atual. Carimbos antigos nulos valem como
    /// versão 1 com o HTML ligado (o estado padrão da identidade quando
    /// aqueles anúncios foram publicados). A mesma regra vive no SQL
    /// (procedures.sql) — o banco é a autoridade; isto aqui é o espelho
    /// em C# para uso em memória/testes.
    /// </summary>
    public static bool IdentidadeDesatualizada(Anuncio a, Configuracao cfgAtual)
    {
        if (a.Estagio is not ("publicado" or "pausado")) return false;
        return (a.TemplateVersao ?? 1) != cfgAtual.TemplateVersao
            || (a.TemplateAtivo ?? true) != cfgAtual.TemplateAtivo;
    }

    /// <summary>Conjuntos prontos de liberações (fonte única — sem flag solta no código).</summary>
    public static void DarTodasLiberacoes(LiberacaoUsuario u)
    {
        u.CriarAnuncios = u.PublicarAnuncios = u.AlterarPreco =
        u.EditarIdentidade = u.EditarBanner = u.EditarMargem = u.EditarLimiteFotos =
        u.EditarIndiceIa = u.ValidarPreco = u.VerRelatorios = true;
        u.AtualizadoEm = DateTime.UtcNow;
    }

    /// <summary>Usuário novo começa sem liberação de EDIÇÃO — ver os
    /// anúncios é de todos, não é liberação; o super usuário libera o resto.</summary>
    public static void DarLiberacoesPadraoNovo(LiberacaoUsuario u)
    {
        u.CriarAnuncios = u.PublicarAnuncios = u.AlterarPreco = u.EditarIdentidade =
        u.EditarBanner = u.EditarMargem = u.EditarLimiteFotos = u.EditarIndiceIa =
        u.ValidarPreco = u.VerRelatorios = false;
        u.AtualizadoEm = DateTime.UtcNow;
    }
}
