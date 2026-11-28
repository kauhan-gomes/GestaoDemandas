using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GestaoDemandas.Infrastructure.Identidade;

public static partial class SemeadorGestora
{
    /// <summary>
    /// Cria a primeira gestora a partir de Seed:GestoraEmail / Seed:GestoraSenha / Seed:GestoraNome
    /// (user-secrets ou variáveis de ambiente), somente se ainda não existir nenhuma gestora.
    /// A senha é provisória: troca obrigatória no primeiro acesso.
    /// </summary>
    public static async Task SemearGestoraInicialAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var config = provider.GetRequiredService<IConfiguration>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SemeadorGestora));

        var email = config["Seed:GestoraEmail"];
        var senha = config["Seed:GestoraSenha"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
        {
            LogSemConfiguracao(logger);
            return;
        }

        var db = provider.GetRequiredService<AppDbContext>();
        if (await db.Users.AnyAsync(u => u.Papel == Papel.Gestora, ct).ConfigureAwait(false))
        {
            return;
        }

        var agora = provider.GetRequiredService<TimeProvider>().GetUtcNow();
        var gestora = new Usuario
        {
            Id = Guid.CreateVersion7(agora),
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            Nome = string.IsNullOrWhiteSpace(config["Seed:GestoraNome"]) ? "Gestora" : config["Seed:GestoraNome"]!.Trim(),
            Papel = Papel.Gestora,
            Ativo = true,
            DeveTrocarSenha = true,
            CriadoEm = agora,
        };

        var resultado = await provider.GetRequiredService<UserManager<Usuario>>().CreateAsync(gestora, senha).ConfigureAwait(false);
        if (!resultado.Succeeded)
        {
            // Sem a senha na mensagem: apenas os motivos.
            throw new InvalidOperationException(
                "Não foi possível criar a gestora inicial: " + string.Join(" ", resultado.Errors.Select(e => e.Description)));
        }

        LogGestoraCriada(logger, gestora.Id);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Seed:GestoraEmail/Seed:GestoraSenha não configurados: a gestora inicial não será criada.")]
    private static partial void LogSemConfiguracao(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Gestora inicial criada ({UsuarioId}); troca de senha obrigatória no primeiro acesso.")]
    private static partial void LogGestoraCriada(ILogger logger, Guid usuarioId);
}
