using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Tickets;
using GestaoDemandas.Infrastructure.Persistencia.Conversores;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string SequenciaNumeroTicket = "ticket_numero_seq";

    public DbSet<Filial> Filiais => Set<Filial>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<ModeloRecorrente> ModelosRecorrentes => Set<ModeloRecorrente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(SequenciaNumeroTicket).StartsAt(1).IncrementsBy(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O PostgreSQL (timestamptz) só aceita offset zero: todo instante é gravado em UTC.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetUtcConverter>();
    }
}
