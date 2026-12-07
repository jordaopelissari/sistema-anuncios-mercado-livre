namespace MpIa.Api.Domain;

// ─────────────────────────────────────────────────────────────────────────────
// As entidades do sistema. Multi-empresa: quase tudo pertence a uma Loja
// (Empresa) — anúncios, usuários, liberações e credenciais são POR LOJA.
// Uma loja nunca enxerga os dados de outra: toda consulta filtra por LojaId.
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

    public List<Anuncio> Anuncios { get; set; } = [];
    public List<LiberacaoUsuario> Liberacoes { get; set; } = [];
}

/// <summary>Um anúncio/produto de uma loja, em algum estágio do funil.</summary>
public class Anuncio
{
    public int Id { get; set; }
    public string LojaId { get; set; } = "";
    public Loja? Loja { get; set; }

    public string Titulo { get; set; } = "";
    public string? FotoKey { get; set; }
    public decimal? Preco { get; set; }
    public int? Estoque { get; set; }
    public string? Sku { get; set; }
    public string? CodigoBarras { get; set; }
    public string? PartNumber { get; set; }
    public string? CodigoOem { get; set; }

    /// <summary>Número MLB quando publicado (a publicação em si é mock).</summary>
    public string? MlId { get; set; }
    /// <summary>fotos | cadastro | revisao | publicado | pausado | finalizado</summary>
    public string Estagio { get; set; } = "fotos";
    public string? Observacoes { get; set; }

    // Estado da identidade visual NO MOMENTO da publicação — comparado com o
    // estado atual para o backend dizer se o anúncio ficou desatualizado.
    public int? TemplateVersao { get; set; }
    public bool? TemplateAtivo { get; set; }

    /// <summary>Quando o anúncio foi republicado com a identidade então
    /// atual, pela republicação em massa (republishAdsWithNewIdentity):
    /// o registro de que a republicação aconteceu — os carimbos passam
    /// para a versão/estado atuais e este instante fica como prova,
    /// mostrada no cartão. Nulo em anúncios nunca republicados assim.</summary>
    public DateTime? TemplateRepublicadoEm { get; set; }

    /// <summary>Preço de mercado (comparáveis do ML — mock) p/ análise de preço.</summary>
    public decimal? PrecoMercado { get; set; }
    /// <summary>sincronizado | falhou | null (retorno simulado da publicação).</summary>
    public string? MlSyncStatus { get; set; }
    public string? MlSyncMensagem { get; set; }

    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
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
/// vez, na resposta da action que a gerou.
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

    /// <summary>Itens por página da lista de cards do painel: 10, 20 ou 50.
    /// O front pede uma página por vez (offset + limit) — sem lista separada
    /// de publicações recentes.</summary>
    public int ItensPorPagina { get; set; } = 10;

    /// <summary>Itens por página da lista da Análise de preços: 5, 10 ou 15.
    /// Configuração SEPARADA da lista de cards — as duas são editadas
    /// juntas na seção "Paginações" das Configurações.</summary>
    public int ItensPorPaginaPrecos { get; set; } = 10;

    /// <summary>Itens por página da lista de Relatórios: 10, 20 ou 50.
    /// Uma TERCEIRA configuração separada, na mesma seção
    /// "Paginações" — a lista de relatórios (e esta configuração) só
    /// existe para quem tem a liberação "Ver relatórios".</summary>
    public int ItensPorPaginaRelatorios { get; set; } = 10;

    /// <summary>Itens por página da fila de republicação (nova
    /// identidade): 10, 20 ou 50. Uma QUARTA configuração separada,
    /// na mesma seção "Paginações" — a fila é trabalhada de pouco
    /// em pouco, uma página por vez, então o tamanho é também o lote
    /// de cada republicação. A fila (e esta configuração) só existe
    /// para quem tem a liberação "Mudar a identidade visual".</summary>
    public int ItensPorPaginaRepublicacao { get; set; } = 10;

    // O interruptor do mock (o isMockEnabled) e os endpoints — lidos do servidor.
    public bool MockAtivo { get; set; } = true;
    public string? ApiEndpoint { get; set; }
    public string? MockEndpoint { get; set; }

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
/// Nenhuma foto e arquivo binario no repo: o base64 mora aqui, no seed.sql
/// e no mock.json (imagens.fotos_exemplo / imagens.logos_padrao), e a API
/// serve cada arquivo em GET /arquivos/{key} com o MimeType da linha.</summary>
public class Arquivo
{
    public string Key { get; set; } = "";                // ex.: "logos/uniao.png"
    public string MimeType { get; set; } = "application/octet-stream";
    public string ConteudoBase64 { get; set; } = "";
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}
