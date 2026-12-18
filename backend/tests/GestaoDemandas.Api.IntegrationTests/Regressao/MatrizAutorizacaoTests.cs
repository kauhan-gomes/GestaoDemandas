using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Regressao;

/// <summary>
/// Matriz de autorização (regressão de segurança): todos os endpoints protegidos × todos os perfis.
/// "Permitido" significa que a autorização deixou passar (qualquer status diferente de 401/403);
/// as regras de negócio de cada endpoint são cobertas nos testes específicos.
/// </summary>
[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class MatrizAutorizacaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private enum Perfil
    {
        Anonimo,
        SenhaProvisoria,
        Funcionario,
        Gestora,
    }

    private enum Esperado
    {
        Exige401,
        Exige403,
        Permitido,
    }

    private Tickets.CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await Tickets.CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    private sealed record Endpoint(string Metodo, string Url, object? Corpo, bool SoGestora, bool AceitaSenhaProvisoria = false);

    [Fact]
    public async Task TodosOsEndpointsRespeitamAPoliticaDeCadaPerfil()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);
        var t = $"/api/tickets/{ticket.Id}";
        var f = $"/api/filiais/{_c.FilialId}";
        var u = $"/api/usuarios/{_c.BrunoId}";

        Endpoint[] endpoints =
        [
            new("GET", "/api/auth/eu", null, SoGestora: false, AceitaSenhaProvisoria: true),
            new("GET", "/api/usuarios", null, SoGestora: true),
            new("GET", "/api/usuarios/carga", null, SoGestora: true),
            new("GET", u, null, SoGestora: true),
            new("POST", "/api/usuarios", new { nome = "X", email = "x@teste.local", papel = "Funcionario", filialId = _c.FilialId, senhaInicial = ApiFactory.GerarSenhaForte() }, SoGestora: true),
            new("PUT", u, new { nome = "Bruno", filialId = _c.FilialId }, SoGestora: true),
            new("POST", $"{u}/redefinir-senha", new { novaSenha = ApiFactory.GerarSenhaForte() }, SoGestora: true),
            new("POST", $"{u}/desativar", null, SoGestora: true),
            new("POST", $"{u}/ativar", null, SoGestora: true),
            new("GET", "/api/filiais/minha", null, SoGestora: false),
            new("GET", "/api/filiais", null, SoGestora: true),
            new("GET", f, null, SoGestora: true),
            new("POST", "/api/filiais", new { nome = $"Filial {Guid.NewGuid():N}", expedientes = new[] { new { dia = "Monday", inicio = "08:00", fim = "18:00" } } }, SoGestora: true),
            new("PUT", f, new { nome = "Filial Centro" }, SoGestora: true),
            new("PUT", $"{f}/expediente", new { expedientes = new[] { new { dia = "Monday", inicio = "08:00", fim = "18:00" } } }, SoGestora: true),
            new("POST", $"{f}/datas-sem-expediente", new { data = "2030-12-25", descricao = "Natal" }, SoGestora: true),
            new("DELETE", $"{f}/datas-sem-expediente/2030-12-25", null, SoGestora: true),
            new("POST", $"{f}/desativar", null, SoGestora: true),
            new("POST", $"{f}/ativar", null, SoGestora: true),
            new("GET", "/api/tickets", null, SoGestora: false),
            new("GET", "/api/tickets/minha-fila", null, SoGestora: false),
            new("GET", t, null, SoGestora: false),
            new("GET", $"{t}/historico", null, SoGestora: false),
            new("POST", "/api/tickets", new { titulo = "X", prioridade = "Baixa", periodicidade = "Avulso", responsavelId = _c.AnaId }, SoGestora: true),
            new("PUT", t, new { titulo = "Conferir caixa", prioridade = "Alta", periodicidade = "Avulso" }, SoGestora: true),
            new("POST", $"{t}/reatribuir", new { responsavelId = _c.AnaId }, SoGestora: true),
            new("POST", $"{t}/cancelar", new { motivo = "Teste de autorização" }, SoGestora: true),
            new("POST", $"{t}/reabrir", new { motivo = "Teste de autorização" }, SoGestora: true),
            new("POST", $"{t}/iniciar", null, SoGestora: false),
            new("POST", $"{t}/finalizar", new { resolucao = "Teste de autorização" }, SoGestora: false),
            new("POST", $"{t}/comentarios", new { texto = "Teste de autorização" }, SoGestora: false),
            new("POST", $"{t}/checklist", new { titulo = "Subtarefa" }, SoGestora: true),
            new("PATCH", $"{t}/checklist/{Guid.NewGuid()}", new { concluido = true }, SoGestora: false),
            new("DELETE", $"{t}/checklist/{Guid.NewGuid()}", null, SoGestora: true),
            new("POST", $"{t}/impedimento", new { motivo = "Teste de autorização" }, SoGestora: false),
            new("POST", $"{t}/retomar", null, SoGestora: false),
            new("POST", $"{t}/pausar", null, SoGestora: false),
            new("POST", $"{t}/retomar-pausa", null, SoGestora: false),
            new("POST", $"{t}/ajustar-horarios", new { inicio = DateTimeOffset.UtcNow.AddMinutes(-5), motivo = "Teste de autorização" }, SoGestora: false),
            new("GET", "/api/modelos-recorrentes", null, SoGestora: true),
            new("GET", $"/api/modelos-recorrentes/{Guid.NewGuid()}", null, SoGestora: true),
            new("POST", "/api/modelos-recorrentes", ModeloValido(), SoGestora: true),
            new("POST", "/api/modelos-recorrentes/previa", ModeloValido(), SoGestora: true),
            new("PUT", $"/api/modelos-recorrentes/{Guid.NewGuid()}", ModeloValido(), SoGestora: true),
            new("POST", $"/api/modelos-recorrentes/{Guid.NewGuid()}/reatribuir", new { responsavelId = _c.AnaId }, SoGestora: true),
            new("POST", $"/api/modelos-recorrentes/{Guid.NewGuid()}/pausar", null, SoGestora: true),
            new("POST", $"/api/modelos-recorrentes/{Guid.NewGuid()}/ativar", null, SoGestora: true),
            new("POST", "/api/modelos-recorrentes/gerar-agora", null, SoGestora: true),
            new("GET", "/api/dashboard", null, SoGestora: false),
            new("GET", "/api/notificacoes", null, SoGestora: false),
            new("POST", $"/api/notificacoes/{Guid.NewGuid()}/ler", null, SoGestora: false),
            new("POST", "/api/notificacoes/ler-todas", null, SoGestora: false),
            new("POST", "/hubs/demandas/negotiate?negotiateVersion=1", null, SoGestora: false),
        ];

        var provisoria = await ClienteComSenhaProvisoriaAsync();
        using var anonimo = _c.Factory.CreateClient();
        var clientes = new Dictionary<Perfil, HttpClient>
        {
            [Perfil.Anonimo] = anonimo,
            [Perfil.SenhaProvisoria] = provisoria,
            [Perfil.Funcionario] = _c.Ana,
            [Perfil.Gestora] = _c.Gestora,
        };

        var divergencias = new List<string>();
        foreach (var perfil in Enum.GetValues<Perfil>())
        {
            foreach (var e in endpoints)
            {
                var esperado = Esperar(perfil, e);
                using var requisicao = new HttpRequestMessage(new HttpMethod(e.Metodo), e.Url);
                if (e.Corpo is not null)
                {
                    requisicao.Content = JsonContent.Create(e.Corpo, options: Json);
                }

                using var resposta = await clientes[perfil].SendAsync(requisicao);
                var status = resposta.StatusCode;
                var ok = esperado switch
                {
                    Esperado.Exige401 => status == HttpStatusCode.Unauthorized,
                    Esperado.Exige403 => status == HttpStatusCode.Forbidden,
                    _ => status is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden),
                };

                if (!ok)
                {
                    divergencias.Add($"{perfil,-16} {e.Metodo,-6} {e.Url} → {(int)status} (esperado: {Descrever(esperado)})");
                }
            }
        }

        provisoria.Dispose();
        divergencias.ShouldBeEmpty(string.Join(Environment.NewLine, divergencias));
    }

    /// <summary>Especificação de acesso por perfil.</summary>
    private static Esperado Esperar(Perfil perfil, Endpoint e) => perfil switch
    {
        Perfil.Anonimo => Esperado.Exige401,
        Perfil.SenhaProvisoria => e.AceitaSenhaProvisoria ? Esperado.Permitido : Esperado.Exige403,
        Perfil.Funcionario => e.SoGestora ? Esperado.Exige403 : Esperado.Permitido,
        _ => Esperado.Permitido,
    };

    private static string Descrever(Esperado e) => e switch
    {
        Esperado.Exige401 => "401",
        Esperado.Exige403 => "403",
        _ => "permitido (≠ 401/403)",
    };

    private object ModeloValido() => new
    {
        titulo = "Abrir loja", prioridade = "Alta", frequencia = "Diaria", somenteDiasUteis = true,
        tipoPrazo = "FimDoExpediente", dataInicio = "2030-01-01", responsavelId = _c.AnaId,
    };

    private async Task<HttpClient> ClienteComSenhaProvisoriaAsync()
    {
        var senha = ApiFactory.GerarSenhaForte();
        (await _c.Gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Carla", email = "carla@teste.local", papel = "Funcionario", filialId = _c.FilialId, senhaInicial = senha,
        }, Json)).EnsureSuccessStatusCode();

        var client = _c.Factory.CreateClient();
        client.ComToken((await client.EntrarComSucessoAsync("carla@teste.local", senha)).TokenAcesso);
        return client;
    }
}
