using System.Text.Json.Serialization;
using GestaoDemandas.Api.Erros;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Infrastructure;
using GestaoDemandas.Infrastructure.Identidade;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorExcecoes>();
builder.Services.AddAuthorization(Politicas.Configurar);
builder.Services.AddRateLimiter(LimitesRequisicao.Configurar);
builder.Services.AdicionarInfraestrutura();
builder.Services.AddScoped<ServicoFiliais>();
builder.Services.AddScoped<ServicoTickets>();
builder.Services.AddScoped<ServicoListagemTickets>();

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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
else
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
