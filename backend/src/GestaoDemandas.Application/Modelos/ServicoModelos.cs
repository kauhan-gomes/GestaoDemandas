using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Modelos;

/// <summary>Casos de uso de modelos recorrentes (somente a gestora) e prévia das próximas gerações.</summary>
public sealed class ServicoModelos(
    IRepositorioModelos repositorio,
    IRepositorioFiliais filiais,
    IConsultaPessoas pessoas,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider tempo)
{
    public const int QuantidadePrevia = 5;

    /// <summary>Janela máxima consultada pela prévia (cobre 5 gerações mensais com folga).</summary>
    private const int JanelaPreviaDias = 400;

    public async Task<IReadOnlyList<ModeloDto>> ListarAsync(Guid? filialId, Guid? responsavelId, bool? ativo, CancellationToken ct)
    {
        var modelos = await repositorio.ListarAsync(filialId, responsavelId, ativo, ct).ConfigureAwait(false);
        var nomesUsuarios = await pessoas.NomesUsuariosAsync(modelos.Select(m => m.ResponsavelId).Distinct().ToList(), ct).ConfigureAwait(false);
        var nomesFiliais = new Dictionary<Guid, string>();
        foreach (var filialId2 in modelos.Select(m => m.FilialId).Distinct())
        {
            nomesFiliais[filialId2] = await pessoas.NomeFilialAsync(filialId2, ct).ConfigureAwait(false) ?? string.Empty;
        }

        return modelos.Select(m => ParaDto(m, nomesFiliais[m.FilialId], nomesUsuarios.GetValueOrDefault(m.ResponsavelId, string.Empty))).ToList();
    }

    public async Task<ModeloDto> ObterAsync(Guid id, CancellationToken ct) =>
        await DetalharAsync(await ObterEntidadeAsync(id, ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    public async Task<ModeloDto> CriarAsync(Ator autor, ConfiguracaoModelo configuracao, Guid responsavelId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        var responsavel = await ValidacaoResponsavel.ValidarAsync(pessoas, responsavelId, ct).ConfigureAwait(false);

        var modelo = ModeloRecorrente.Criar(configuracao.ParaDominio(), responsavel.FilialId!.Value, responsavel.Id, autor, tempo.GetUtcNow());
        repositorio.Adicionar(modelo);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(modelo, ct).ConfigureAwait(false);
    }

    public async Task<ModeloDto> AtualizarAsync(Ator autor, Guid id, ConfiguracaoModelo configuracao, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        var modelo = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        modelo.Atualizar(autor, configuracao.ParaDominio());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(modelo, ct).ConfigureAwait(false);
    }

    public async Task<ModeloDto> ReatribuirAsync(Ator autor, Guid id, Guid responsavelId, CancellationToken ct)
    {
        var modelo = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        var responsavel = await ValidacaoResponsavel.ValidarAsync(pessoas, responsavelId, ct).ConfigureAwait(false);
        modelo.Reatribuir(autor, responsavel.Id, responsavel.FilialId!.Value);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(modelo, ct).ConfigureAwait(false);
    }

    public async Task PausarAsync(Ator autor, Guid id, CancellationToken ct)
    {
        (await ObterEntidadeAsync(id, ct).ConfigureAwait(false)).Pausar(autor);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
    }

    public async Task AtivarAsync(Ator autor, Guid id, CancellationToken ct)
    {
        (await ObterEntidadeAsync(id, ct).ConfigureAwait(false)).Ativar(autor);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Próximas gerações (a partir de hoje no fuso da filial, ou da data de início se for futura),
    /// com o prazo já calculado. Funciona antes de salvar o modelo.
    /// </summary>
    public async Task<IReadOnlyList<PreviaGeracaoDto>> PreviaAsync(ConfiguracaoModelo configuracao, Guid responsavelId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        var dados = configuracao.ParaDominio();
        var responsavel = await ValidacaoResponsavel.ValidarAsync(pessoas, responsavelId, ct).ConfigureAwait(false);
        var filial = await filiais.ObterAsync(responsavel.FilialId!.Value, ct).ConfigureAwait(false)
            ?? throw new NaoEncontradoException("Filial não encontrada.");
        var calendario = filial.Calendario();

        var hoje = calendario.DataLocal(tempo.GetUtcNow());
        var de = dados.DataInicio > hoje ? dados.DataInicio : hoje;
        var ate = de.AddDays(JanelaPreviaDias);
        if (dados.DataFim is { } dataFim && dataFim < ate)
        {
            ate = dataFim;
        }

        if (ate < de)
        {
            return [];
        }

        return AgendaRecorrencia.Ocorrencias(dados.Regra, calendario, de, ate)
            .Take(QuantidadePrevia)
            .Select(o => new PreviaGeracaoDto(o.ChavePeriodo, o.DataGeracao, o.InstanteGeracao, CalculadoraPrazo.Calcular(dados.RegraPrazo, o, calendario)))
            .ToList();
    }

    private async Task<ModeloRecorrente> ObterEntidadeAsync(Guid id, CancellationToken ct) =>
        await repositorio.ObterAsync(id, ct).ConfigureAwait(false)
        ?? throw new NaoEncontradoException("Modelo recorrente não encontrado.");

    private async Task<ModeloDto> DetalharAsync(ModeloRecorrente m, CancellationToken ct)
    {
        var nomes = await pessoas.NomesUsuariosAsync([m.ResponsavelId], ct).ConfigureAwait(false);
        var filial = await pessoas.NomeFilialAsync(m.FilialId, ct).ConfigureAwait(false);
        return ParaDto(m, filial ?? string.Empty, nomes.GetValueOrDefault(m.ResponsavelId, string.Empty));
    }

    private static ModeloDto ParaDto(ModeloRecorrente m, string filialNome, string responsavelNome) => new(
        m.Id,
        m.Titulo,
        m.Descricao,
        m.Prioridade,
        m.Regra.Frequencia,
        m.Regra.DiaSemana,
        m.Regra.DiaMes,
        m.Regra.SomenteDiasUteis,
        m.RegraPrazo.Tipo,
        m.RegraPrazo.Dias,
        m.RegraPrazo.Hora,
        m.RegraPrazo.EmDiasUteis,
        m.DataInicio,
        m.DataFim,
        m.Ativo,
        m.FilialId,
        filialNome,
        m.ResponsavelId,
        responsavelNome,
        m.CriadoEm,
        m.Checklist,
        m.TempoEstimadoMinutos);
}
