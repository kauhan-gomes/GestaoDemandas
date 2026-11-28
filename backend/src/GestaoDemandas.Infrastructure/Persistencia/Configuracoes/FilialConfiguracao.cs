using GestaoDemandas.Domain.Filiais;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoDemandas.Infrastructure.Persistencia.Configuracoes;

internal sealed class FilialConfiguracao : IEntityTypeConfiguration<Filial>
{
    public void Configure(EntityTypeBuilder<Filial> builder)
    {
        builder.ToTable("filiais");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Nome).HasMaxLength(Filial.TamanhoMaximoNome).IsRequired();
        builder.HasIndex(f => f.Nome).IsUnique();
        builder.Property(f => f.FusoHorario).HasMaxLength(64).IsRequired();
        builder.UsarConcorrenciaOtimista();

        // Expediente semanal e datas sem expediente fazem parte do agregado: gravados como jsonb na própria filial.
        builder.OwnsMany(f => f.Expedientes, e =>
        {
            e.ToJson("expedientes");
            e.Property(x => x.Dia).HasConversion<string>();
            e.Property(x => x.Inicio);
            e.Property(x => x.Fim);
        });
        builder.Navigation(f => f.Expedientes).HasField("_expedientes").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(f => f.DatasSemExpediente, d =>
        {
            d.ToJson("datas_sem_expediente");
            d.Property(x => x.Data);
            d.Property(x => x.Descricao).HasMaxLength(DataSemExpediente.TamanhoMaximoDescricao);
        });
        builder.Navigation(f => f.DatasSemExpediente).HasField("_datasSemExpediente").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
