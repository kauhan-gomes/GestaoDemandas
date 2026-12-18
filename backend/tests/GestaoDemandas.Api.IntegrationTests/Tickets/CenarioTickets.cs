using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Tickets;

public sealed record ImpedimentoResposta(string Motivo, DateTimeOffset InicioEm, DateTimeOffset? FimEm);

public sealed record ComentarioResposta(Guid Id, Guid AutorId, string AutorNome, string Texto, DateTimeOffset Em);

public sealed record ItemChecklistResposta(Guid Id, int Ordem, string Titulo, bool Concluido, DateTimeOffset? ConcluidoEm);

public sealed record TicketResposta(
    Guid Id,
    long Numero,
    string Codigo,
    string Titulo,
    string? Descricao,
    string Status,
    string Prioridade,
    string Periodicidade,
    DateTimeOffset? Prazo,
    bool Atrasado,
    Guid FilialId,
    string FilialNome,
    Guid ResponsavelId,
    string ResponsavelNome,
    DateTimeOffset? IniciadoEm,
    DateTimeOffset? FinalizadoEm,
    string? Resolucao,
    DateTimeOffset CriadoEm,
    uint Versao,
    List<ImpedimentoResposta> Impedimentos,
    List<ComentarioResposta> Comentarios,
    List<ItemChecklistResposta> Checklist,
    bool EmPausa = false,
    int? TempoEstimadoMinutos = null,
    int MinutosPausadosAcumulados = 0,
    DateTimeOffset? PausaAtualInicioEm = null);

public sealed record EventoResposta(
    string Tipo,
    DateTimeOffset Em,
    Guid? AutorId,
    string AutorNome,
    string? Motivo,
    Dictionary<string, string?> Antes,
    Dictionary<string, string?> Depois);

/// <summary>Cenário real via API: gestora, uma filial e dois funcionários (Ana e Bruno) com senha definitiva.</summary>
public sealed class CenarioTickets : IAsyncDisposable
{
    private CenarioTickets(ApiFactory factory) => Factory = factory;

    public ApiFactory Factory { get; }

    public HttpClient Gestora { get; private set; } = null!;

    public HttpClient Ana { get; private set; } = null!;

    public HttpClient Bruno { get; private set; } = null!;

    public Guid FilialId { get; private set; }

    public Guid AnaId { get; private set; }

    public Guid BrunoId { get; private set; }

    public Guid GestoraId { get; private set; }

    public static async Task<CenarioTickets> CriarAsync(BancoDeTestes banco)
    {
        await banco.LimparAsync();
        var cenario = new CenarioTickets(new ApiFactory(banco));
        var (gestora, sessao) = await cenario.Factory.GestoraAutenticadaAsync();
        cenario.Gestora = gestora;
        cenario.GestoraId = sessao.Usuario.Id;

        using var filial = await gestora.PostAsJsonAsync("/api/filiais", new
        {
            nome = "Filial Centro",
            expedientes = new[] { new { dia = "Monday", inicio = "08:00", fim = "18:00" } },
        }, Json);
        cenario.FilialId = (await filial.Content.ReadFromJsonAsync<Filiais.FilialResposta>(Json))!.Id;

        (cenario.Ana, cenario.AnaId) = await cenario.FuncionarioAsync("Ana", "ana@teste.local");
        (cenario.Bruno, cenario.BrunoId) = await cenario.FuncionarioAsync("Bruno", "bruno@teste.local");
        return cenario;
    }

    public async Task<(HttpClient, Guid)> FuncionarioAsync(string nome, string email)
    {
        var senha = ApiFactory.GerarSenhaForte();
        using var criar = await Gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome, email, papel = "Funcionario", filialId = FilialId, senhaInicial = senha,
        }, Json);
        criar.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await criar.Content.ReadFromJsonAsync<UsuarioResposta>(Json))!.Id;
        var client = Factory.CreateClient();
        client.ComToken((await client.PrimeiroAcessoAsync(email, senha, ApiFactory.GerarSenhaForte())).TokenAcesso);
        return (client, id);
    }

    public async Task<TicketResposta> CriarTicketAsync(Guid responsavelId, DateTimeOffset? prazo = null, string titulo = "Conferir caixa")
    {
        using var resposta = await Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo,
            descricao = "Conferência diária do caixa",
            prioridade = "Alta",
            periodicidade = "Avulso",
            prazo,
            responsavelId,
        }, Json);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<TicketResposta>(Json))!;
    }

    public static async Task<TicketResposta> LerAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<TicketResposta>(Json))!;
    }

    public async ValueTask DisposeAsync()
    {
        Gestora.Dispose();
        Ana.Dispose();
        Bruno.Dispose();
        await Factory.DisposeAsync();
    }
}
