using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using GestaoDemandas.Api.Erros;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Dashboard;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Application.Modelos;
using GestaoDemandas.Application.Recorrencia;
using GestaoDemandas.Api.Recorrencia;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Infrastructure;
using GestaoDemandas.Infrastructure.Identidade;

var builder = WebApplication.CreateBuilder(args);

// JSON: enums como texto e escape de caracteres HTML (<, >, &, ') em todas as respostas (defesa em profundidade contra XSS).
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Default;
    });
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Encoder = JavaScriptEncoder.Default);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorExcecoes>();
builder.Services.AddAuthorization(Politicas.Configurar);
builder.Services.AddRateLimiter(LimitesRequisicao.Configurar);
builder.Services.AdicionarInfraestrutura();
builder.Services.AddScoped<ServicoFiliais>();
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

app.UseExceptionHandler();
app.Use(async (contexto, proximo) =>
{
    var cabecalhos = contexto.Response.Headers;
    cabecalhos.XContentTypeOptions = "nosniff";
    cabecalhos.XFrameOptions = "DENY";
    cabecalhos["Referrer-Policy"] = "no-referrer";
    cabecalhos.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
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

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
