using GestaoDemandas.Domain.Notificacoes;
using GestaoDemandas.Domain.Tickets;
using GestaoDemandas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoDemandas.Infrastructure.Persistencia.Configuracoes;

internal sealed class NotificacaoConfiguracao : IEntityTypeConfiguration<Notificacao>
{
    public void Configure(EntityTypeBuilder<Notificacao> builder)
    {
        builder.ToTable("notificacoes");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Tipo).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(n => n.Titulo).HasMaxLength(Notificacao.TamanhoMaximoTitulo).IsRequired();
        builder.Property(n => n.Mensagem).HasMaxLength(Notificacao.TamanhoMaximoMensagem).IsRequired();
        builder.Ignore(n => n.Lida);

        builder.HasOne<Usuario>().WithMany().HasForeignKey(n => n.DestinatarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Ticket>().WithMany().HasForeignKey(n => n.TicketId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => new { n.DestinatarioId, n.LidaEm, n.CriadaEm });
    }
}
