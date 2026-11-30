using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;

namespace GestaoDemandas.Application.Filiais;

/// <summary>Casos de uso de filiais: cadastro, expediente semanal e datas sem expediente.</summary>
public sealed class ServicoFiliais(
    IRepositorioFiliais repositorio,
    IConsultaPessoas pessoas,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider tempo)
{
    public const string FusoPadrao = "America/Sao_Paulo";

    public async Task<IReadOnlyList<FilialResumoDto>> ListarAsync(bool? ativa, CancellationToken ct) =>
        (await repositorio.ListarAsync(ativa, ct).ConfigureAwait(false))
            .Select(f => new FilialResumoDto(f.Id, f.Nome, f.FusoHorario, f.Ativa))
            .ToList();

    public async Task<FilialDto> ObterAsync(Guid id, CancellationToken ct) =>
        ParaDto(await ObterEntidadeAsync(id, ct).ConfigureAwait(false));

    /// <summary>Retorna o expediente e feriados da filial vinculada ao usuário autenticado.</summary>
    public async Task<FilialDto> ObterMinhaAsync(Ator ator, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        var info = await pessoas.ResponsavelAsync(ator.Id, ct).ConfigureAwait(false);
        return info?.FilialId is { } filialId
            ? ParaDto(await ObterEntidadeAsync(filialId, ct).ConfigureAwait(false))
            : throw new NaoEncontradoException("Usuário sem filial vinculada.");
    }

    public async Task<FilialDto> CriarAsync(Ator autor, NovaFilial dados, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dados);
        await GarantirNomeLivreAsync(dados.Nome, null, ct).ConfigureAwait(false);

        var filial = Filial.Criar(
            autor,
            dados.Nome,
            string.IsNullOrWhiteSpace(dados.FusoHorario) ? FusoPadrao : dados.FusoHorario,
            ParaDominio(dados.Expedientes),
            tempo.GetUtcNow());

        repositorio.Adicionar(filial);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return ParaDto(filial);
    }

    public async Task<FilialDto> RenomearAsync(Ator autor, Guid id, string nome, CancellationToken ct)
    {
        var filial = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        await GarantirNomeLivreAsync(nome, id, ct).ConfigureAwait(false);
        filial.Renomear(autor, nome);
        return await SalvarAsync(filial, ct).ConfigureAwait(false);
    }

    public async Task<FilialDto> DefinirExpedienteAsync(Ator autor, Guid id, IReadOnlyList<ExpedienteDto> expedientes, CancellationToken ct)
    {
        var filial = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        filial.DefinirExpediente(autor, ParaDominio(expedientes));
        return await SalvarAsync(filial, ct).ConfigureAwait(false);
    }

    public async Task<FilialDto> AdicionarDataSemExpedienteAsync(Ator autor, Guid id, DateOnly data, string descricao, CancellationToken ct)
    {
        var filial = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        filial.AdicionarDataSemExpediente(autor, data, descricao);
        return await SalvarAsync(filial, ct).ConfigureAwait(false);
    }

    public async Task<FilialDto> RemoverDataSemExpedienteAsync(Ator autor, Guid id, DateOnly data, CancellationToken ct)
    {
        var filial = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        filial.RemoverDataSemExpediente(autor, data);
        return await SalvarAsync(filial, ct).ConfigureAwait(false);
    }

    public async Task DesativarAsync(Ator autor, Guid id, CancellationToken ct)
    {
        var filial = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        filial.Desativar(autor);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
    }

    public async Task AtivarAsync(Ator autor, Guid id, CancellationToken ct)
    {
        var filial = await ObterEntidadeAsync(id, ct).ConfigureAwait(false);
        filial.Ativar(autor);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
    }

    private async Task<FilialDto> SalvarAsync(Filial filial, CancellationToken ct)
    {
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return ParaDto(filial);
    }

    private async Task<Filial> ObterEntidadeAsync(Guid id, CancellationToken ct) =>
        await repositorio.ObterAsync(id, ct).ConfigureAwait(false)
        ?? throw new NaoEncontradoException("Filial não encontrada.");

    private async Task GarantirNomeLivreAsync(string nome, Guid? ignorarId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(nome) && await repositorio.NomeEmUsoAsync(nome.Trim(), ignorarId, ct).ConfigureAwait(false))
        {
            throw new ConflitoException("Já existe uma filial com este nome.");
        }
    }

    private static List<Expediente> ParaDominio(IReadOnlyList<ExpedienteDto> expedientes)
    {
        ArgumentNullException.ThrowIfNull(expedientes);
        return expedientes.Select(e => new Expediente(e.Dia, e.Inicio, e.Fim)).ToList();
    }

    private static FilialDto ParaDto(Filial f) => new(
        f.Id,
        f.Nome,
        f.FusoHorario,
        f.Ativa,
        f.Expedientes.Select(e => new ExpedienteDto(e.Dia, e.Inicio, e.Fim)).ToList(),
        f.DatasSemExpediente.OrderBy(d => d.Data).Select(d => new DataSemExpedienteDto(d.Data, d.Descricao)).ToList());
}
