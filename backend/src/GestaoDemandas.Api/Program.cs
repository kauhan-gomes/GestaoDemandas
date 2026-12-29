using GestaoDemandas.Api.Recorrencia;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Api.TempoReal;
using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Dashboard;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Application.Modelos;
using GestaoDemandas.Application.Notificacoes;
using GestaoDemandas.Application.Recorrencia;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Infrastructure;
using GestaoDemandas.Infrastructure.Identidade;
using Kauhan.Backend.Web.Hosting;
using Kauhan.Backend.Web.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureKauhanContainerPort();

builder.Services.AddControllers();
builder.Services.AddKauhanSafeJson();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddOpenApi();
builder.Services.AddKauhanProblemDetails(o =>
{
    o.UnexpectedErrorDetail = "Ocorreu um erro inesperado. Tente novamente.";
    o.CustomExceptionMapper = ex => ex switch
    {
        DbUpdateConcurrencyException => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflito.",
            Detail = "O registro foi alterado por outra pessoa. Recarregue e tente novamente.",
        },
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflito.",
            Detail = "Já existe um registro com estes dados.",
        },
        _ => null,
    };
});
builder.Services.AddAuthorization(Politicas.Configurar);
builder.Services.AddRateLimiter(LimitesRequisicao.Configurar);
builder.Services.AddSignalR();
builder.Services.AdicionarInfraestrutura();
builder.Services.AddScoped<IPublicadorTempoReal, PublicadorSignalR>();
builder.Services.AddScoped<ServicoFiliais>();
builder.Services.AddScoped<ServicoNotificacoes>();
builder.Services.AddScoped<ServicoTickets>();
builder.Services.AddScoped<ServicoListagemTickets>();
builder.Services.AddScoped<ServicoDashboard>();
builder.Services.AddScoped<ServicoModelos>();
builder.Services.AddScoped<ServicoGeracaoRecorrente>();
builder.Services.AddSingleton(builder.Configuration.GetSection(OpcoesRecorrencia.Secao).Get<OpcoesRecorrencia>() ?? new OpcoesRecorrencia());
builder.Services.AddHostedService<GeradorRecorrenciasHostedService>();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrarNaInicializacao"))
{
    await app.Services.MigrarBancoAsync().ConfigureAwait(false);
}

await app.Services.SemearGestoraInicialAsync().ConfigureAwait(false);

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseKauhanSecurityHeaders();

// Documento OpenAPI só fora de produção (dev e testes de contrato).
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testes"))
{
    app.MapOpenApi().AllowAnonymous();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Health check interno (ex.: Render) acessa por HTTP direto; demais rotas redirecionam para HTTPS.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase),
    ramo => ramo.UseHttpsRedirection());

app.UseKauhanSpaStaticAssets();

// UseRouting explícito após UseStaticFiles garante que arquivos reais em wwwroot (.js, .css, fontes)
// sejam servidos com seu MIME type antes de qualquer endpoint (incluindo o fallback da SPA).
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();
app.MapHub<DemandasHub>(DemandasHub.Rota);
app.MapKauhanSpaFallback();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
