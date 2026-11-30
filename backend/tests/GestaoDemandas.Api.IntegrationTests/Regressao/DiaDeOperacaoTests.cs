using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Filiais;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Api.IntegrationTests.Tickets;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Regressao;

/// <summary>
/// Um dia de operação de ponta a ponta, só pela API: 3 filiais (seg–sex, com sábado, com feriado),
/// 2 funcionários por filial trabalhando em paralelo e a gestora reatribuindo e cancelando ao mesmo tempo.
/// </summary>
[Collection(ColecaoBanco.Nome)]
public sealed class DiaDeOperacaoTests(BancoDeTestes banco)
{
    private sealed record Funcionario(string Nome, Guid Id, Guid FilialId, HttpClient Client);

    [Fact]
    public async Task VariasFiliaisEFuncionariosOperandoAoMesmoTempoMantemFilasEHistoricosConsistentes()
    {
        await banco.LimparAsync();
        await using var factory = new ApiFactory(banco);
        var (gestora, _) = await factory.GestoraAutenticadaAsync();

        // 1) Gestora monta as filiais.
        var centro = await CriarFilialAsync(gestora, "Centro", SegASex());
        var norte = await CriarFilialAsync(gestora, "Norte", [.. SegASex(), new { dia = "Saturday", inicio = "08:00", fim = "12:00" }]);
        var sul = await CriarFilialAsync(gestora, "Sul", SegASex());
        (await gestora.PostAsJsonAsync($"/api/filiais/{sul}/datas-sem-expediente", new { data = "2026-12-25", descricao = "Natal" }, Json))
            .EnsureSuccessStatusCode();

        // 2) Dois funcionários por filial, cada um faz o primeiro acesso.
        var funcionarios = new List<Funcionario>();
        foreach (var (filial, nomeFilial) in new[] { (centro, "centro"), (norte, "norte"), (sul, "sul") })
        {
            for (var i = 1; i <= 2; i++)
            {
                funcionarios.Add(await CriarFuncionarioAsync(factory, gestora, $"Func {nomeFilial} {i}", $"f{i}.{nomeFilial}@teste.local", filial));
            }
        }

        // 3) Três tickets na fila de cada um.
        var tickets = new Dictionary<Guid, List<TicketResposta>>();
        foreach (var f in funcionarios)
        {
            tickets[f.Id] = [];
            foreach (var (titulo, prioridade) in new[] { ("Abrir loja", "Urgente"), ("Conferir estoque", "Media"), ("Relatório", "Baixa") })
            {
                using var r = await gestora.PostAsJsonAsync("/api/tickets", new
                {
                    titulo = $"{titulo} - {f.Nome}", prioridade, periodicidade = "Avulso", responsavelId = f.Id,
                    prazo = DateTimeOffset.UtcNow.AddDays(2),
                }, Json);
                r.StatusCode.ShouldBe(HttpStatusCode.Created);
                tickets[f.Id].Add((await r.Content.ReadFromJsonAsync<TicketResposta>(Json))!);
            }
        }

        // 4) Todos trabalham em paralelo; a gestora reatribui e cancela ao mesmo tempo (em tickets que ninguém está mexendo).
        var sul1 = funcionarios.Single(f => f.Nome == "Func sul 1");
        var sul2 = funcionarios.Single(f => f.Nome == "Func sul 2");
        var norte1 = funcionarios.Single(f => f.Nome == "Func norte 1");
        var ticketReatribuido = tickets[sul1.Id][2];
        var ticketCancelado = tickets[norte1.Id][2];

        var trabalho = funcionarios.Select(f => TrabalharAsync(f, tickets[f.Id][0], tickets[f.Id][1])).ToList();
        trabalho.Add(Task.Run(async () =>
        {
            await CenarioTickets.LerAsync(await gestora.PostAsJsonAsync($"/api/tickets/{ticketReatribuido.Id}/reatribuir", new { responsavelId = sul2.Id }, Json));
            await CenarioTickets.LerAsync(await gestora.PostAsJsonAsync($"/api/tickets/{ticketCancelado.Id}/cancelar", new { motivo = "Não será mais necessário" }, Json));
        }));
        await Task.WhenAll(trabalho);

        // 5) Conferências.
        // Cada funcionário: 1 concluído, 1 em andamento (passou por impedimento), 1 aberto; exceto ajustes da gestora.
        foreach (var f in funcionarios)
        {
            var fila = await ListarAsync(f.Client, "/api/tickets/minha-fila?tamanhoPagina=100");
            fila.Itens.ShouldAllBe(i => i.ResponsavelId == f.Id, $"fila isolada de {f.Nome}");
            fila.Itens.ShouldNotContain(i => i.Status == "Concluido" || i.Status == "Cancelado");

            var esperadoNaFila = f.Id == sul1.Id || f.Id == norte1.Id ? 1 : f.Id == sul2.Id ? 3 : 2;
            fila.Total.ShouldBe(esperadoNaFila, f.Nome);
        }

        var porFilial = new Dictionary<Guid, int>
        {
            [centro] = (await ListarAsync(gestora, $"/api/tickets?filialId={centro}")).Total,
            [norte] = (await ListarAsync(gestora, $"/api/tickets?filialId={norte}")).Total,
            [sul] = (await ListarAsync(gestora, $"/api/tickets?filialId={sul}")).Total,
        };
        porFilial.Values.ShouldAllBe(total => total == 6); // reatribuição dentro da mesma filial não muda o total

        (await ListarAsync(gestora, "/api/tickets?status=Concluido")).Total.ShouldBe(6);
        (await ListarAsync(gestora, "/api/tickets?status=EmAndamento")).Total.ShouldBe(6);
        (await ListarAsync(gestora, "/api/tickets?status=Cancelado")).Total.ShouldBe(1);
        (await ListarAsync(gestora, "/api/tickets")).Total.ShouldBe(18);

        // Funcionário de uma filial não enxerga ticket de outra, nem pelo endereço.
        var deOutraFilial = tickets[funcionarios.Single(f => f.Nome == "Func centro 1").Id][0];
        (await norte1.Client.GetAsync($"/api/tickets/{deOutraFilial.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Histórico do ticket que passou por todo o fluxo.
        var historico = (await gestora.GetFromJsonAsync<List<EventoResposta>>($"/api/tickets/{tickets[sul2.Id][1].Id}/historico", Json))!;
        historico.Select(e => e.Tipo).ShouldBe(["Criado", "Iniciado", "ImpedimentoSinalizado", "Retomado"]);
        historico.Skip(1).ShouldAllBe(e => e.AutorNome == "Func sul 2");

        gestora.Dispose();
        foreach (var f in funcionarios)
        {
            f.Client.Dispose();
        }
    }

    /// <summary>Rotina do funcionário: conclui o urgente e deixa o segundo em andamento depois de um impedimento.</summary>
    private static async Task TrabalharAsync(Funcionario f, TicketResposta primeiro, TicketResposta segundo)
    {
        await CenarioTickets.LerAsync(await f.Client.PostAsync($"/api/tickets/{primeiro.Id}/iniciar", null));
        await CenarioTickets.LerAsync(await f.Client.PostAsync($"/api/tickets/{segundo.Id}/iniciar", null));
        await CenarioTickets.LerAsync(await f.Client.PostAsJsonAsync($"/api/tickets/{segundo.Id}/impedimento", new { motivo = "Aguardando entrega" }, Json));
        await CenarioTickets.LerAsync(await f.Client.PostAsJsonAsync($"/api/tickets/{primeiro.Id}/finalizar", new { resolucao = "Atendimento concluído conforme procedimento." }, Json));
        await CenarioTickets.LerAsync(await f.Client.PostAsync($"/api/tickets/{segundo.Id}/retomar", null));
    }

    private static object[] SegASex() =>
    [
        new { dia = "Monday", inicio = "08:00", fim = "18:00" },
        new { dia = "Tuesday", inicio = "08:00", fim = "18:00" },
        new { dia = "Wednesday", inicio = "08:00", fim = "18:00" },
        new { dia = "Thursday", inicio = "08:00", fim = "18:00" },
        new { dia = "Friday", inicio = "08:00", fim = "18:00" },
    ];

    private static async Task<Guid> CriarFilialAsync(HttpClient gestora, string nome, object[] expedientes)
    {
        using var r = await gestora.PostAsJsonAsync("/api/filiais", new { nome = $"Filial {nome}", expedientes }, Json);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await r.Content.ReadFromJsonAsync<FilialResposta>(Json))!.Id;
    }

    private static async Task<Funcionario> CriarFuncionarioAsync(ApiFactory factory, HttpClient gestora, string nome, string email, Guid filialId)
    {
        var senha = ApiFactory.GerarSenhaForte();
        using var r = await gestora.PostAsJsonAsync("/api/usuarios", new { nome, email, papel = "Funcionario", filialId, senhaInicial = senha }, Json);
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await r.Content.ReadFromJsonAsync<UsuarioResposta>(Json))!.Id;
        var client = factory.CreateClient();
        client.ComToken((await client.PrimeiroAcessoAsync(email, senha, ApiFactory.GerarSenhaForte())).TokenAcesso);
        return new Funcionario(nome, id, filialId, client);
    }

    private static async Task<PaginaResposta> ListarAsync(HttpClient client, string url)
    {
        using var resposta = await client.GetAsync(url);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<PaginaResposta>(Json))!;
    }
}
