using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace GestaoDemandas.Api.Seguranca;

public static class LimitesRequisicao
{
    public const string Autenticacao = nameof(Autenticacao);
    private const int PadraoPorMinuto = 10;

    /// <summary>Limita tentativas nos endpoints de autenticação por IP (mitiga força bruta), respondendo 429.</summary>
    public static void Configurar(RateLimiterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(Autenticacao, contexto =>
        {
            var limite = contexto.RequestServices.GetRequiredService<IConfiguration>()
                .GetValue("RateLimit:Autenticacao:PermissoesPorMinuto", PadraoPorMinuto);
            var ip = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

            return RateLimitPartition.GetFixedWindowLimiter(
                string.Create(CultureInfo.InvariantCulture, $"{ip}:{limite}"),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limite,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                });
        });
    }
}
