using System.Security.Cryptography;
using GestaoDemandas.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GestaoDemandas.Api.IntegrationTests.Infra;

/// <summary>
/// Sobe a API real em memória apontando para o banco de testes. A chave JWT e a senha
/// da gestora inicial são geradas aleatoriamente a cada execução (nenhum segredo no código).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string EmailGestora = "gestora@teste.local";

    private readonly BancoDeTestes _banco;
    private readonly int _limiteAutenticacaoPorMinuto;
    private readonly bool _geradorHabilitado;
    private readonly string _chaveJwt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public ApiFactory(BancoDeTestes banco, int limiteAutenticacaoPorMinuto = 1000, bool geradorHabilitado = false)
    {
        _banco = banco;
        _limiteAutenticacaoPorMinuto = limiteAutenticacaoPorMinuto;
        _geradorHabilitado = geradorHabilitado;
        ClientOptions.BaseAddress = new Uri("https://localhost"); // cookies Secure exigem HTTPS
    }

    public string SenhaInicialGestora { get; } = GerarSenhaForte();

    public static string GerarSenhaForte() =>
        "Aa1-" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseSetting($"ConnectionStrings:{DependencyInjection.ChaveConnectionString}", _banco.ConnectionString);
        builder.UseSetting("Database:MigrarNaInicializacao", "false");
        builder.UseSetting("Jwt:Emissor", "gestao-demandas-testes");
        builder.UseSetting("Jwt:Audiencia", "gestao-demandas-testes");
        builder.UseSetting("Jwt:ChaveAssinatura", _chaveJwt);
        builder.UseSetting("Seed:GestoraNome", "Gestora de Teste");
        builder.UseSetting("Seed:GestoraEmail", EmailGestora);
        builder.UseSetting("Seed:GestoraSenha", SenhaInicialGestora);
        builder.UseSetting("Recorrencia:Habilitado", _geradorHabilitado ? "true" : "false");
        builder.UseSetting("RateLimit:Autenticacao:PermissoesPorMinuto", _limiteAutenticacaoPorMinuto.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
