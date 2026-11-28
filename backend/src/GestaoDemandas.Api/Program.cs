using GestaoDemandas.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AdicionarInfraestrutura();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrarNaInicializacao"))
{
    await app.Services.MigrarBancoAsync().ConfigureAwait(false);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
