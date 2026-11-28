using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoDemandas.Infrastructure.Persistencia.Configuracoes;

internal sealed class UsuarioConfiguracao : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuarios");
        builder.Property(u => u.Nome).HasMaxLength(Usuario.TamanhoMaximoNome).IsRequired();
        builder.Property(u => u.Papel).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Filial>().WithMany().HasForeignKey(u => u.FilialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(u => new { u.Papel, u.Ativo });
    }
}

internal sealed class RefreshTokenConfiguracao : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Hash).HasMaxLength(64).IsRequired();
        builder.HasIndex(r => r.Hash).IsUnique();
        builder.HasIndex(r => new { r.UsuarioId, r.RevogadoEm });
        builder.HasOne<Usuario>().WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        builder.UsarConcorrenciaOtimista();
    }
}
