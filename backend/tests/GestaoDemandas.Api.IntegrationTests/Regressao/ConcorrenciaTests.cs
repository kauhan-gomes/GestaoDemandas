using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Api.IntegrationTests.Tickets;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Regressao;

/// <summary>Concorrência real: requisições disparadas ao mesmo tempo contra a API + PostgreSQL.</summary>
[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class ConcorrenciaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    [Fact]
    public async Task IniciarECancelarAoMesmoTempoDeixamOTicketConsistente()
    {
        for (var rodada = 0; rodada < 5; rodada++)
        {
            var ticket = await _c.CriarTicketAsync(_c.AnaId, titulo: $"Rodada {rodada}");

            var respostas = await Task.WhenAll(
                _c.Ana.PostAsync($"/api/tickets/{ticket.Id}/iniciar", null),
                _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/cancelar", new { motivo = "Cancelado em paralelo" }, Json));

            var sucessos = respostas.Count(r => r.StatusCode == HttpStatusCode.OK);
            sucessos.ShouldBeInRange(1, 2, $"rodada {rodada}");
            respostas.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.Conflict
                || r.StatusCode == HttpStatusCode.UnprocessableEntity);

            // O estado final e o histórico precisam contar a mesma história.
            var final = await CenarioTickets.LerAsync(await _c.Gestora.GetAsync($"/api/tickets/{ticket.Id}"));
            var historico = (await _c.Gestora.GetFromJsonAsync<List<EventoResposta>>($"/api/tickets/{ticket.Id}/historico", Json))!;
            historico.Count.ShouldBe(1 + sucessos, $"rodada {rodada}: um evento por ação bem-sucedida");
            historico[^1].Depois["Status"].ShouldBe(final.Status);

            foreach (var r in respostas)
            {
                r.Dispose();
            }
        }
    }

    [Fact]
    public async Task DuasAcoesIguaisSimultaneasSoUmaVale()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => _c.Ana.PostAsync($"/api/tickets/{ticket.Id}/iniciar", null)));

        respostas.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        var historico = (await _c.Ana.GetFromJsonAsync<List<EventoResposta>>($"/api/tickets/{ticket.Id}/historico", Json))!;
        historico.Count(e => e.Tipo == "Iniciado").ShouldBe(1);
        foreach (var r in respostas)
        {
            r.Dispose();
        }
    }

    [Fact]
    public async Task FiliaisComOMesmoNomeCriadasAoMesmoTempoSoUmaEhGravada()
    {
        var corpo = new { nome = "Filial Disputada", expedientes = new[] { new { dia = "Monday", inicio = "08:00", fim = "18:00" } } };

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => _c.Gestora.PostAsJsonAsync("/api/filiais", corpo, Json)));

        respostas.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);
        await using var db = banco.NovoContexto();
        (await db.Filiais.CountAsync(f => f.Nome == "Filial Disputada")).ShouldBe(1);
        foreach (var r in respostas)
        {
            r.Dispose();
        }
    }

    [Fact]
    public async Task RenovacoesSimultaneasComOMesmoRefreshTokenSoUmaVale()
    {
        using var client = _c.Factory.CreateClient(new() { HandleCookies = false, BaseAddress = new Uri("https://localhost") });

        var senha = ApiFactory.GerarSenhaForte();
        (await _c.Gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Dora", email = "dora@teste.local", papel = "Funcionario", filialId = _c.FilialId, senhaInicial = senha,
        }, Json)).EnsureSuccessStatusCode();
        using var entrada = await client.EntrarAsync("dora@teste.local", senha);
        var cookie = entrada.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("gd_refresh=", StringComparison.Ordinal)).Split(';')[0];

        var respostas = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/renovar");
            req.Headers.Add("Cookie", cookie);
            return client.SendAsync(req);
        }));

        respostas.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBeLessThanOrEqualTo(1);
        respostas.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).ShouldBeGreaterThanOrEqualTo(2);
        foreach (var r in respostas)
        {
            r.Dispose();
        }
    }
}
