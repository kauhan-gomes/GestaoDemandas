using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Tickets;
using GestaoDemandas.Infrastructure.Identidade;
using GestaoDemandas.Infrastructure.Persistencia.Conversores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoDemandas.Infrastructure.Persistencia.Configuracoes;

internal sealed class ModeloRecorrenteConfiguracao : IEntityTypeConfiguration<ModeloRecorrente>
{
    public void Configure(EntityTypeBuilder<ModeloRecorrente> builder)
    {
        builder.ToTable("modelos_recorrentes");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Titulo).HasMaxLength(DadosTicket.TamanhoMaximoTitulo).IsRequired();
        builder.Property(m => m.Descricao).HasMaxLength(DadosTicket.TamanhoMaximoDescricao);
        builder.Property(m => m.Prioridade).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.TempoEstimadoMinutos);
        builder.Property(m => m.Checklist)
            .HasConversion<ListaTextosJsonConverter, ListaTextosComparer>()
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb");
        builder.UsarConcorrenciaOtimista();

        // Value objects mapeados como tipos complexos (colunas na própria tabela).
        builder.ComplexProperty(m => m.Regra, r =>
        {
            r.Property(x => x.Frequencia).HasConversion<string>().HasMaxLength(10).HasColumnName("frequencia");
            r.Property(x => x.DiaSemana).HasConversion<string>().HasMaxLength(10).HasColumnName("dia_semana");
            r.Property(x => x.DiaMes).HasColumnName("dia_mes");
            r.Property(x => x.SomenteDiasUteis).HasColumnName("somente_dias_uteis");
        });

        builder.ComplexProperty(m => m.RegraPrazo, p =>
        {
            p.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20).HasColumnName("tipo_prazo");
            p.Property(x => x.Dias).HasColumnName("prazo_dias");
            p.Property(x => x.Hora).HasColumnName("prazo_hora");
            p.Property(x => x.EmDiasUteis).HasColumnName("prazo_em_dias_uteis");
        });

        builder.HasOne<Filial>().WithMany().HasForeignKey(m => m.FilialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(m => m.ResponsavelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.Ativo, m.FilialId });
        builder.HasIndex(m => m.ResponsavelId);
    }
}
