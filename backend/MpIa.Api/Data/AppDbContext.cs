using Microsoft.EntityFrameworkCore;
using MpIa.Api.Domain;

namespace MpIa.Api.Data;

/// <summary>
/// O banco (PostgreSQL). EF Core com nomes de tabela/coluna em snake_case,
/// iguais aos do SQL em database/schema.sql — o script foi GERADO deste modelo.
/// Para mudar o banco: mude a entidade, rode `dotnet ef migrations add ...`
/// (ver README) e regenere o schema.sql.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Loja> Lojas => Set<Loja>();
    public DbSet<Anuncio> Anuncios => Set<Anuncio>();
    public DbSet<LiberacaoUsuario> Liberacoes => Set<LiberacaoUsuario>();
    public DbSet<Credencial> Credenciais => Set<Credencial>();
    public DbSet<SolicitacaoCredencial> Solicitacoes => Set<SolicitacaoCredencial>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();
    public DbSet<CatalogoConsulta> CatalogoConsulta => Set<CatalogoConsulta>();
    public DbSet<Arquivo> Arquivos => Set<Arquivo>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Loja>(e =>
        {
            e.ToTable("lojas");
            e.HasKey(x => x.Id);
            e.HasMany(x => x.Anuncios).WithOne(x => x.Loja)
                .HasForeignKey(x => x.LojaId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Liberacoes).WithOne()
                .HasForeignKey(x => x.LojaId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Anuncio>(e =>
        {
            e.ToTable("anuncios");
            e.HasIndex(x => x.LojaId);
            e.HasIndex(x => new { x.LojaId, x.Sku });
            e.Property(x => x.Preco).HasColumnType("numeric(12,2)");
            e.Property(x => x.PrecoMercado).HasColumnType("numeric(12,2)");
        });

        b.Entity<LiberacaoUsuario>(e =>
        {
            e.ToTable("liberacoes_usuario");
            // Um usuário tem UMA linha de liberações por loja.
            e.HasIndex(x => new { x.LojaId, x.Username }).IsUnique();
        });

        b.Entity<Credencial>(e =>
        {
            e.ToTable("credenciais");
            e.HasIndex(x => x.Username).IsUnique();
        });

        b.Entity<SolicitacaoCredencial>(e => e.ToTable("solicitacoes_credencial"));
        b.Entity<Configuracao>(e =>
        {
            e.ToTable("configuracoes");
            e.Property(x => x.TaxaVendaPercent).HasColumnType("numeric(6,2)");
        });
        b.Entity<CatalogoConsulta>(e =>
        {
            e.ToTable("catalogo_consulta");
            e.HasIndex(x => x.Sku);
            e.HasIndex(x => x.CodigoBarras);
            e.Property(x => x.Preco).HasColumnType("numeric(12,2)");
        });
        b.Entity<Arquivo>(e =>
        {
            e.ToTable("arquivos");
            e.HasKey(x => x.Key);
        });

        // Convenção snake_case para todas as colunas.
        foreach (var entity in b.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
                property.SetColumnName(ParaSnakeCase(property.Name));
            foreach (var key in entity.GetKeys())
                key.SetName(ParaSnakeCase(key.GetName() ?? ""));
            foreach (var fk in entity.GetForeignKeys())
                fk.SetConstraintName(ParaSnakeCase(fk.GetConstraintName() ?? ""));
            foreach (var index in entity.GetIndexes())
                index.SetDatabaseName(ParaSnakeCase(index.GetDatabaseName() ?? ""));
        }
    }

    private static string ParaSnakeCase(string nome) =>
        string.Concat(nome.Select((c, i) =>
            char.IsUpper(c) ? (i > 0 ? "_" : "") + char.ToLowerInvariant(c) : c.ToString()));
}
