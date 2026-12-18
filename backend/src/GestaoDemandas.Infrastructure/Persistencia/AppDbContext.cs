using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Notificacoes;
using GestaoDemandas.Domain.Tickets;
using GestaoDemandas.Infrastructure.Identidade;
using GestaoDemandas.Infrastructure.Persistencia.Conversores;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<Usuario, Guid>(options)
{
    public const string SequenciaNumeroTicket = "ticket_numero_seq";

    public DbSet<Filial> Filiais => Set<Filial>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<ModeloRecorrente> ModelosRecorrentes => Set<ModeloRecorrente>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Notificacao> Notificacoes => Set<Notificacao>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityUserClaim<Guid>>().ToTable("usuario_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("usuario_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("usuario_tokens");

        builder.HasSequence<long>(SequenciaNumeroTicket).StartsAt(1).IncrementsBy(1);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O PostgreSQL (timestamptz) só aceita offset zero: todo instante é gravado em UTC.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetUtcConverter>();
    }
}
