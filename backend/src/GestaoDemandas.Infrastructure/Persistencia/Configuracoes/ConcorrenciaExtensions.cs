using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoDemandas.Infrastructure.Persistencia.Configuracoes;

internal static class ConcorrenciaExtensions
{
    /// <summary>
    /// Concorrência otimista com a coluna de sistema xmin do PostgreSQL: se outro usuário
    /// alterou a linha depois da leitura, o SaveChanges lança DbUpdateConcurrencyException.
    /// </summary>
    public static void UsarConcorrenciaOtimista<T>(this EntityTypeBuilder<T> builder)
        where T : class =>
        builder.Property<uint>("Versao").HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
}
