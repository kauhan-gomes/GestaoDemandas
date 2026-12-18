using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using GestaoDemandas.Api.Erros;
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
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

// Render define a porta em PORT sem precisar de shell no container chiseled.
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    int.TryParse(Environment.GetEnvironmentVariable("PORT"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var porta) &&
    porta is > 0 and <= 65535)
{
    builder.WebHost.UseUrls(string.Create(CultureInfo.InvariantCulture, $"http://0.0.0.0:{porta}"));
}

// JSON: enums como texto e escape de caracteres HTML (<, >, &, ') em todas as respostas (defesa em profundidade contra XSS).
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Default;
    });
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Encoder = JavaScriptEncoder.Default);
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorExcecoes>();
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
app.Use(async (contexto, proximo) =>
{
    var cabecalhos = contexto.Response.Headers;
    cabecalhos.XContentTypeOptions = "nosniff";
    cabecalhos.XFrameOptions = "DENY";
    cabecalhos["Referrer-Policy"] = "no-referrer";
    cabecalhos.ContentSecurityPolicy = contexto.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        ? "default-src 'none'; frame-ancestors 'none'"
        : "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await proximo(contexto).ConfigureAwait(false);
});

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

var temSpa = !string.IsNullOrEmpty(app.Environment.WebRootPath) &&
    File.Exists(Path.Combine(app.Environment.WebRootPath, "index.html"));

if (temSpa)
{
    app.UseDefaultFiles();
    app.UseStaticFiles(new StaticFileOptions
    {
        OnPrepareResponse = ctx =>
        {
            var nome = ctx.File.Name;
            // index.html e ícones/manifesto na raiz sempre revalidam para nunca servir versão antiga do cache.
            if (nome.Equals("index.html", StringComparison.OrdinalIgnoreCase) ||
                nome.StartsWith("favicon.", StringComparison.OrdinalIgnoreCase) ||
                nome.EndsWith(".webmanifest", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Context.Response.Headers.CacheControl = "no-cache";
            }
        },
    });
}

// UseRouting explícito após UseStaticFiles garante que arquivos reais em wwwroot (.js, .css, fontes)
// sejam servidos com seu MIME type antes de qualquer endpoint (incluindo o fallback da SPA).
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();
app.MapHub<DemandasHub>(DemandasHub.Rota);

if (temSpa)
{
    app.MapFallbackToFile("{*path:regex(^(?!api(?:/|$)|hubs(?:/|$)).*$)}", "index.html").AllowAnonymous();
}

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
