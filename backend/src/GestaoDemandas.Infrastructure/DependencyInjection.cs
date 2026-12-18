using GestaoDemandas.Application.Autenticacao;
using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Dashboard;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Application.Modelos;
using GestaoDemandas.Application.Notificacoes;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Application.Usuarios;
using GestaoDemandas.Infrastructure.Identidade;
using GestaoDemandas.Infrastructure.Persistencia;
using GestaoDemandas.Infrastructure.Persistencia.Repositorios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GestaoDemandas.Infrastructure;

public static class DependencyInjection
{
    public const string ChaveConnectionString = "Default";

    public static IServiceCollection AdicionarInfraestrutura(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        // A connection string é lida ao criar o DbContext (e não no registro), para respeitar
        // a configuração final do host, inclusive a dos testes de integração.
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString(ChaveConnectionString);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"ConnectionStrings:{ChaveConnectionString} não configurada (use dotnet user-secrets em dev ou variável de ambiente).");
            }

            options.UseNpgsql(NormalizadorConnectionString.ParaNpgsql(connectionString)).UseSnakeCaseNamingConvention();
        });

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("banco");
        services.AddScoped<IUnidadeDeTrabalho, UnidadeDeTrabalho>();
        services.AddScoped<IRepositorioFiliais, RepositorioFiliais>();
        services.AddScoped<IRepositorioTickets, RepositorioTickets>();
        services.AddScoped<IConsultaPessoas, ConsultaPessoas>();
        services.AddScoped<IConsultaTickets, ConsultaTickets>();
        services.AddScoped<IConsultaDashboard, ConsultaDashboard>();
        services.AddScoped<IRepositorioModelos, RepositorioModelos>();
        services.AddScoped<IRepositorioNotificacoes, RepositorioNotificacoes>();
        services.AdicionarIdentidade();
        return services;
    }

    private static void AdicionarIdentidade(this IServiceCollection services)
    {
        services.AddIdentityCore<Usuario>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 10;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<DescritorErrosIdentidadePt>();

        services.AddOptions<OpcoesJwt>()
            .BindConfiguration(OpcoesJwt.Secao)
            .ValidateDataAnnotations()
            .Validate(o => o.ChaveValida(), $"Jwt:ChaveAssinatura deve ser Base64 com ao menos {OpcoesJwt.TamanhoMinimoChaveBytes} bytes.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OpcoesJwt>>((bearer, jwt) =>
            {
                var config = jwt.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = config.Emissor,
                    ValidateAudience = true,
                    ValidAudience = config.Audiencia,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(config.ChaveEmBytes()),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role",
                };
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) &&
                            ctx.HttpContext.Request.Path.StartsWithSegments("/hubs/demandas", StringComparison.OrdinalIgnoreCase))
                        {
                            ctx.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        services.AddScoped<EmissorTokens>();
        services.AddScoped<IServicoAutenticacao, ServicoAutenticacao>();
        services.AddScoped<IServicoUsuarios, ServicoUsuarios>();
    }

    /// <summary>Aplica as migrations pendentes. Usado na inicialização quando Database:MigrarNaInicializacao = true.</summary>
    public static async Task MigrarBancoAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }
}
