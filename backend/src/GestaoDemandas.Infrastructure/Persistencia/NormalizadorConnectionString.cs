using Npgsql;

namespace GestaoDemandas.Infrastructure.Persistencia;

/// <summary>
/// Aceita tanto a connection string padrão do Npgsql ("Host=...;Database=...") quanto
/// URIs PostgreSQL entregues por provedores de nuvem como o Render ("postgres://user:pass@host:5432/db").
/// </summary>
public static class NormalizadorConnectionString
{
    public static string ParaNpgsql(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var limpa = connectionString.Trim();
        if (!limpa.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !limpa.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return limpa;
        }

        var uri = new Uri(limpa);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            SslMode = SslMode.Prefer,
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var partes = uri.UserInfo.Split(':', 2);
            builder.Username = Uri.UnescapeDataString(partes[0]);
            if (partes.Length == 2)
            {
                builder.Password = Uri.UnescapeDataString(partes[1]);
            }
        }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var par in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = par.Split('=', 2);
                var chave = Uri.UnescapeDataString(kv[0]).Trim();
                var valor = kv.Length == 2 ? Uri.UnescapeDataString(kv[1]).Trim() : string.Empty;
                if (chave.Equals("sslmode", StringComparison.OrdinalIgnoreCase) &&
                    Enum.TryParse<SslMode>(valor, ignoreCase: true, out var ssl))
                {
                    builder.SslMode = ssl;
                }
            }
        }

        return builder.ConnectionString;
    }
}
