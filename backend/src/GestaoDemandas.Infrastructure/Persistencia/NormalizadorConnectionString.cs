using Kauhan.Backend.Web.Persistence;

namespace GestaoDemandas.Infrastructure.Persistencia;

/// <summary>
/// Fachada de compatibilidade delegando ao normalizador oficial do Kauhan.Backend.Web.
/// </summary>
public static class NormalizadorConnectionString
{
    public static string ParaNpgsql(string connectionString) =>
        PostgresConnectionStringNormalizer.Normalize(connectionString);
}
