using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Tickets;
using GestaoDemandas.Infrastructure.Identidade;
using GestaoDemandas.Infrastructure.Persistencia.Conversores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoDemandas.Infrastructure.Persistencia.Configuracoes;

internal sealed class TicketConfiguracao : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("tickets");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Numero)
            .HasDefaultValueSql($"nextval('{AppDbContext.SequenciaNumeroTicket}')")
            .ValueGeneratedOnAdd();
        builder.HasIndex(t => t.Numero).IsUnique();

        builder.Property(t => t.Titulo).HasMaxLength(DadosTicket.TamanhoMaximoTitulo).IsRequired();
        builder.Property(t => t.Descricao).HasMaxLength(DadosTicket.TamanhoMaximoDescricao);
        builder.Property(t => t.Resolucao).HasMaxLength(Textos.TamanhoMaximoResolucao);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Prioridade).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Periodicidade).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.TempoEstimadoMinutos);
        builder.Property(t => t.ChavePeriodo).HasMaxLength(10);
        builder.Ignore(t => t.EmPausa);
        builder.UsarConcorrenciaOtimista();

        builder.HasOne<Filial>().WithMany().HasForeignKey(t => t.FilialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ModeloRecorrente>().WithMany().HasForeignKey(t => t.ModeloRecorrenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(t => t.ResponsavelId).OnDelete(DeleteBehavior.Restrict);

        // Idempotência da geração recorrente: um ticket por modelo e período.
        builder.HasIndex(t => new { t.ModeloRecorrenteId, t.ChavePeriodo })
            .IsUnique()
            .HasFilter("modelo_recorrente_id IS NOT NULL");

        // Índices para a fila do executor, listas por filial e calendário.
        builder.HasIndex(t => new { t.ResponsavelId, t.Status });
        builder.HasIndex(t => new { t.FilialId, t.Status });
        builder.HasIndex(t => t.Prazo);

        // Eventos e impedimentos pertencem ao agregado: sempre carregados com o ticket
        // (as regras de ordem cronológica e de impedimento dependem deles).
        builder.HasMany(t => t.Eventos).WithOne().HasForeignKey("TicketId").IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(t => t.Eventos).HasField("_eventos").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();

        builder.HasMany(t => t.Impedimentos).WithOne().HasForeignKey("TicketId").IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(t => t.Impedimentos).HasField("_impedimentos").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();

        builder.HasMany(t => t.Pausas).WithOne().HasForeignKey("TicketId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Pausas).HasField("_pausas").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();

        builder.HasMany(t => t.Comentarios).WithOne().HasForeignKey("TicketId").IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(t => t.Comentarios).HasField("_comentarios").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();

        builder.HasMany(t => t.Checklist).WithOne().HasForeignKey("TicketId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Checklist).HasField("_checklist").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class EventoTicketConfiguracao : IEntityTypeConfiguration<EventoTicket>
{
    public void Configure(EntityTypeBuilder<EventoTicket> builder)
    {
        builder.ToTable("ticket_eventos");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Tipo).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Motivo).HasMaxLength(Textos.TamanhoMaximoMotivo);
        builder.Property(e => e.Antes).HasConversion<DicionarioJsonConverter, DicionarioImutavelComparer>().HasColumnType("jsonb");
        builder.Property(e => e.Depois).HasConversion<DicionarioJsonConverter, DicionarioImutavelComparer>().HasColumnType("jsonb");
        builder.HasIndex("TicketId", nameof(EventoTicket.Em));
    }
}

internal sealed class ImpedimentoConfiguracao : IEntityTypeConfiguration<Impedimento>
{
    public void Configure(EntityTypeBuilder<Impedimento> builder)
    {
        builder.ToTable("ticket_impedimentos");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Motivo).HasMaxLength(Textos.TamanhoMaximoMotivo).IsRequired();
        builder.Ignore(i => i.EmAberto);
        builder.HasIndex("TicketId");
    }
}

internal sealed class PausaExecucaoConfiguracao : IEntityTypeConfiguration<PausaExecucao>
{
    public void Configure(EntityTypeBuilder<PausaExecucao> builder)
    {
        builder.ToTable("ticket_pausas");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Observacao).HasMaxLength(Textos.TamanhoMaximoMotivo);
        builder.Ignore(p => p.EmAberto);
        builder.HasIndex("TicketId");
    }
}

internal sealed class ComentarioTicketConfiguracao : IEntityTypeConfiguration<ComentarioTicket>
{
    public void Configure(EntityTypeBuilder<ComentarioTicket> builder)
    {
        builder.ToTable("ticket_comentarios");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Texto).HasMaxLength(Textos.TamanhoMaximoComentario).IsRequired();
        builder.HasOne<Usuario>().WithMany().HasForeignKey(c => c.AutorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("TicketId", nameof(ComentarioTicket.Em));
    }
}

internal sealed class ItemChecklistConfiguracao : IEntityTypeConfiguration<ItemChecklist>
{
    public void Configure(EntityTypeBuilder<ItemChecklist> builder)
    {
        builder.ToTable("ticket_checklist_itens");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Ordem).IsRequired();
        builder.Property(i => i.Titulo).HasMaxLength(ItemChecklist.TamanhoMaximoTitulo).IsRequired();
        builder.Property(i => i.Concluido).IsRequired();
        builder.HasOne<Usuario>().WithMany().HasForeignKey(i => i.ConcluidoPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("TicketId", nameof(ItemChecklist.Ordem));
    }
}
