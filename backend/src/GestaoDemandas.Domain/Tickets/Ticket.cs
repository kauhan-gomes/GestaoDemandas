using System.Globalization;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;

namespace GestaoDemandas.Domain.Tickets;

/// <summary>
/// Demanda atribuída a um responsável. Agregado raiz: concentra a máquina de estados,
/// os períodos de impedimento e o histórico de auditoria (toda alteração gera um evento).
/// </summary>
public sealed class Ticket
{
    private static readonly IReadOnlyDictionary<string, string?> Vazio = new Dictionary<string, string?>();

    private readonly List<EventoTicket> _eventos = [];
    private readonly List<Impedimento> _impedimentos = [];
    private readonly List<PausaExecucao> _pausas = [];
    private readonly List<ComentarioTicket> _comentarios = [];
    private readonly List<ItemChecklist> _checklist = [];

    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private Ticket()
    {
        Titulo = null!;
    }

    private Ticket(
        Guid id,
        DadosTicket dados,
        Guid filialId,
        Guid responsavelId,
        Guid? criadoPorId,
        DateTimeOffset criadoEm,
        Guid? modeloRecorrenteId,
        string? chavePeriodo)
    {
        Id = id;
        Titulo = dados.Titulo;
        Descricao = dados.Descricao;
        Prioridade = dados.Prioridade;
        Periodicidade = dados.Periodicidade;
        Prazo = dados.Prazo;
        TempoEstimadoMinutos = dados.TempoEstimadoMinutos;
        FilialId = filialId;
        ResponsavelId = responsavelId;
        CriadoPorId = criadoPorId;
        CriadoEm = criadoEm;
        ModeloRecorrenteId = modeloRecorrenteId;
        ChavePeriodo = chavePeriodo;
        Status = StatusTicket.Aberto;

        for (var i = 0; i < dados.Checklist.Count; i++)
        {
            _checklist.Add(new ItemChecklist(i, dados.Checklist[i], criadoEm));
        }
    }

    public Guid Id { get; private set; }

    /// <summary>Número sequencial legível (TK-000123), atribuído pelo banco.</summary>
    public long Numero { get; private set; }

    public string Titulo { get; private set; }

    public string? Descricao { get; private set; }

    public Prioridade Prioridade { get; private set; }

    public Periodicidade Periodicidade { get; private set; }

    public StatusTicket Status { get; private set; }

    public DateTimeOffset? Prazo { get; private set; }

    public int? TempoEstimadoMinutos { get; private set; }

    public Guid FilialId { get; private set; }

    public Guid ResponsavelId { get; private set; }

    public DateTimeOffset? IniciadoEm { get; private set; }

    public DateTimeOffset? FinalizadoEm { get; private set; }

    /// <summary>Relato do que foi feito registrado pelo responsável na conclusão do ticket.</summary>
    public string? Resolucao { get; private set; }

    public Guid? ModeloRecorrenteId { get; private set; }

    public string? ChavePeriodo { get; private set; }

    /// <summary>Gestora que criou; null quando gerado automaticamente por modelo.</summary>
    public Guid? CriadoPorId { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public IReadOnlyList<EventoTicket> Eventos => _eventos;

    public IReadOnlyList<Impedimento> Impedimentos => _impedimentos;

    public IReadOnlyList<PausaExecucao> Pausas => _pausas;

    public IReadOnlyList<ComentarioTicket> Comentarios => _comentarios;

    public IReadOnlyList<ItemChecklist> Checklist => _checklist;

    public bool EmPausa => Status == StatusTicket.EmAndamento && _pausas.Any(p => p.EmAberto);

    private bool Finalizado => Status is StatusTicket.Concluido or StatusTicket.Cancelado;

    // ---------- Criação ----------

    public static Ticket CriarAvulso(DadosTicket dados, Guid filialId, Guid responsavelId, Ator autor, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("criar tickets");
        Ids.GarantirFilialEResponsavel(filialId, responsavelId);
        GarantirPrazoFuturo(dados.Prazo, agora);

        var ticket = new Ticket(Guid.CreateVersion7(agora), dados, filialId, responsavelId, autor.Id, agora, null, null);
        ticket.Registrar(TipoEventoTicket.Criado, autor.Id, agora, null, Vazio, ticket.Retrato());
        return ticket;
    }

    /// <summary>Gera o ticket de uma ocorrência de modelo recorrente (ação do sistema).</summary>
    public static Ticket GerarDeModelo(ModeloRecorrente modelo, Ocorrencia ocorrencia, CalendarioFilial calendario, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(calendario);

        if (!modelo.Ativo)
        {
            throw new DomainException("Modelo recorrente pausado não gera tickets.");
        }

        var dados = new DadosTicket(
            modelo.Titulo,
            modelo.Descricao,
            modelo.Prioridade,
            PeriodicidadeDe(modelo.Regra.Frequencia),
            CalculadoraPrazo.Calcular(modelo.RegraPrazo, ocorrencia, calendario),
            modelo.Checklist,
            modelo.TempoEstimadoMinutos);

        var ticket = new Ticket(
            Guid.CreateVersion7(agora), dados, modelo.FilialId, modelo.ResponsavelId, null, agora, modelo.Id, ocorrencia.ChavePeriodo);
        ticket.Registrar(TipoEventoTicket.Criado, null, agora, null, Vazio, ticket.Retrato());
        return ticket;
    }

    // ---------- Consultas ----------

    /// <summary>Atrasado: tem prazo, o prazo passou e o ticket não foi concluído nem cancelado.</summary>
    public bool EstaAtrasado(DateTimeOffset agora) => Prazo is { } prazo && prazo < agora && !Finalizado;

    // ---------- Execução (responsável) ----------

    public void Iniciar(Ator ator, DateTimeOffset agora)
    {
        GarantirResponsavel(ator);
        GarantirStatus("iniciar", StatusTicket.Aberto);
        GarantirOrdemCronologica(agora);

        IniciadoEm = agora;
        MudarStatus(StatusTicket.EmAndamento, TipoEventoTicket.Iniciado, ator.Id, agora, null);
    }

    public void Finalizar(Ator ator, string resolucao, DateTimeOffset agora)
    {
        GarantirResponsavel(ator);
        GarantirStatus("finalizar", StatusTicket.EmAndamento);
        var relato = Textos.Resolucao(resolucao);
        GarantirOrdemCronologica(agora);

        EncerrarPausaAberta(agora);
        var antes = Dados(("Status", Status.ToString()), ("Resolucao", Resolucao));
        Resolucao = relato;
        FinalizadoEm = agora;
        Status = StatusTicket.Concluido;
        Registrar(TipoEventoTicket.Finalizado, ator.Id, agora, null, antes, Dados(("Status", Status.ToString()), ("Resolucao", Resolucao)));
    }

    public void Comentar(Ator ator, string texto, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(ator);
        if (!ator.EhGestora && ator.Id != ResponsavelId)
        {
            throw new DomainException("Somente o responsável ou a gestora pode comentar neste ticket.");
        }

        if (Status == StatusTicket.Cancelado)
        {
            throw new DomainException("Não é possível comentar em um ticket cancelado.");
        }

        var limpo = Textos.Comentario(texto);
        _comentarios.Add(new ComentarioTicket(ator.Id, limpo, agora));
    }

    public void SinalizarImpedimento(Ator ator, string motivo, DateTimeOffset agora)
    {
        GarantirResponsavel(ator);
        GarantirStatus("sinalizar impedimento", StatusTicket.Aberto, StatusTicket.EmAndamento);
        var texto = Textos.Motivo(motivo);
        GarantirOrdemCronologica(agora);

        EncerrarPausaAberta(agora);
        _impedimentos.Add(new Impedimento(texto, agora));
        MudarStatus(StatusTicket.EmImpedimento, TipoEventoTicket.ImpedimentoSinalizado, ator.Id, agora, texto);
    }

    public void Pausar(Ator ator, DateTimeOffset agora, string? observacao = null)
    {
        GarantirResponsavel(ator);
        GarantirStatus("pausar", StatusTicket.EmAndamento);
        if (EmPausa)
        {
            throw new DomainException("A execução deste ticket já está pausada.");
        }

        var texto = Textos.Opcional(observacao, Textos.TamanhoMaximoMotivo, "A observação da pausa");
        GarantirOrdemCronologica(agora);

        _pausas.Add(new PausaExecucao(agora, texto));
        Registrar(TipoEventoTicket.Pausado, ator.Id, agora, texto, Dados(("EmPausa", "false")), Dados(("EmPausa", "true")));
    }

    public void RetomarPausa(Ator ator, DateTimeOffset agora)
    {
        GarantirResponsavel(ator);
        GarantirStatus("retomar a pausa de", StatusTicket.EmAndamento);
        if (!EmPausa)
        {
            throw new DomainException("A execução deste ticket não está pausada.");
        }

        GarantirOrdemCronologica(agora);

        EncerrarPausaAberta(agora);
        Registrar(TipoEventoTicket.Retomado, ator.Id, agora, null, Dados(("EmPausa", "true")), Dados(("EmPausa", "false")));
    }

    public void Retomar(Ator ator, DateTimeOffset agora)
    {
        GarantirResponsavel(ator);
        GarantirStatus("retomar", StatusTicket.EmImpedimento);
        GarantirOrdemCronologica(agora);

        EncerrarImpedimentoAberto(agora);
        MudarStatus(IniciadoEm is null ? StatusTicket.Aberto : StatusTicket.EmAndamento, TipoEventoTicket.Retomado, ator.Id, agora, null);
    }

    /// <summary>
    /// Ajusta os horários reais de início e (se concluído) fim. Exige motivo e fica auditado.
    /// Não pode cortar um período de impedimento.
    /// </summary>
    public void AjustarHorarios(Ator ator, DateTimeOffset inicio, DateTimeOffset? fim, string motivo, DateTimeOffset agora)
    {
        GarantirResponsavel(ator);
        GarantirStatus("ajustar horários", StatusTicket.EmAndamento, StatusTicket.EmImpedimento, StatusTicket.Concluido);
        if (IniciadoEm is null)
        {
            throw new DomainException("O ticket ainda não foi iniciado.");
        }

        var texto = Textos.Motivo(motivo);
        GarantirOrdemCronologica(agora);
        ValidarNovosHorarios(inicio, fim, agora);

        var antes = Dados(("IniciadoEm", Formatar(IniciadoEm)), ("FinalizadoEm", Formatar(FinalizadoEm)));
        IniciadoEm = inicio;
        FinalizadoEm = fim;
        var depois = Dados(("IniciadoEm", Formatar(IniciadoEm)), ("FinalizadoEm", Formatar(FinalizadoEm)));

        Registrar(TipoEventoTicket.HorariosAjustados, ator.Id, agora, texto, antes, depois);
    }

    // ---------- Gestão (gestora) ----------

    public void Editar(Ator autor, DadosTicket dados, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(dados);
        autor.GarantirGestora("editar tickets");
        GarantirNaoFinalizado("editar");

        if (ModeloRecorrenteId is not null && dados.Periodicidade != Periodicidade)
        {
            throw new DomainException("A periodicidade de um ticket gerado por modelo não pode ser alterada.");
        }

        GarantirOrdemCronologica(agora);
        if (dados.Prazo != Prazo)
        {
            GarantirPrazoFuturo(dados.Prazo, agora);
        }

        var antes = new Dictionary<string, string?>();
        var depois = new Dictionary<string, string?>();
        Comparar("Titulo", Titulo, dados.Titulo, antes, depois);
        Comparar("Descricao", Descricao, dados.Descricao, antes, depois);
        Comparar("Prioridade", Prioridade.ToString(), dados.Prioridade.ToString(), antes, depois);
        Comparar("Periodicidade", Periodicidade.ToString(), dados.Periodicidade.ToString(), antes, depois);
        Comparar("Prazo", Formatar(Prazo), Formatar(dados.Prazo), antes, depois);
        Comparar("TempoEstimadoMinutos", Formatar(TempoEstimadoMinutos), Formatar(dados.TempoEstimadoMinutos), antes, depois);

        if (antes.Count == 0)
        {
            return;
        }

        Titulo = dados.Titulo;
        Descricao = dados.Descricao;
        Prioridade = dados.Prioridade;
        Periodicidade = dados.Periodicidade;
        Prazo = dados.Prazo;
        TempoEstimadoMinutos = dados.TempoEstimadoMinutos;
        Registrar(TipoEventoTicket.Editado, autor.Id, agora, null, antes, depois);
    }

    public void Reatribuir(Ator autor, Guid novoResponsavelId, Guid novaFilialId, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("reatribuir tickets");
        GarantirNaoFinalizado("reatribuir");
        Ids.GarantirFilialEResponsavel(novaFilialId, novoResponsavelId);

        if (novoResponsavelId == ResponsavelId)
        {
            throw new DomainException("O ticket já está atribuído a este responsável.");
        }

        GarantirOrdemCronologica(agora);

        if (Status == StatusTicket.EmAndamento && !EmPausa)
        {
            _pausas.Add(new PausaExecucao(agora, "Pausado ao reatribuir para outro responsável"));
        }

        var antes = Dados(("ResponsavelId", Formatar(ResponsavelId)), ("FilialId", Formatar(FilialId)));
        ResponsavelId = novoResponsavelId;
        FilialId = novaFilialId;
        var depois = Dados(("ResponsavelId", Formatar(ResponsavelId)), ("FilialId", Formatar(FilialId)));

        Registrar(TipoEventoTicket.Reatribuido, autor.Id, agora, null, antes, depois);
    }

    public void Cancelar(Ator autor, string motivo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("cancelar tickets");
        GarantirNaoFinalizado("cancelar");
        var texto = Textos.Motivo(motivo);
        GarantirOrdemCronologica(agora);

        EncerrarImpedimentoAberto(agora);
        EncerrarPausaAberta(agora);
        MudarStatus(StatusTicket.Cancelado, TipoEventoTicket.Cancelado, autor.Id, agora, texto);
    }

    public void Reabrir(Ator autor, string motivo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("reabrir tickets");
        GarantirStatus("reabrir", StatusTicket.Concluido);
        var texto = Textos.Motivo(motivo);
        GarantirOrdemCronologica(agora);

        FinalizadoEm = null;
        MudarStatus(StatusTicket.EmAndamento, TipoEventoTicket.Reaberto, autor.Id, agora, texto);
    }

    // ---------- Checklist (subtarefas) ----------

    public ItemChecklist AdicionarItemChecklist(Ator autor, string titulo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("alterar o checklist do ticket");
        GarantirNaoFinalizado("alterar o checklist de");

        if (_checklist.Count >= ItemChecklist.QuantidadeMaximaItens)
        {
            throw new DomainException($"O checklist pode ter no máximo {ItemChecklist.QuantidadeMaximaItens} itens.");
        }

        var texto = Textos.ItemChecklist(titulo);
        var ordem = _checklist.Count == 0 ? 0 : _checklist.Max(i => i.Ordem) + 1;
        var item = new ItemChecklist(ordem, texto, agora);
        _checklist.Add(item);
        return item;
    }

    public void AlternarItemChecklist(Ator ator, Guid itemId, bool concluido, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(ator);
        if (!ator.EhGestora && ator.Id != ResponsavelId)
        {
            throw new DomainException("Somente o responsável ou a gestora podem atualizar o checklist.");
        }

        GarantirNaoFinalizado("atualizar o checklist de");
        var item = _checklist.SingleOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("Item de checklist não encontrado.");

        item.DefinirEstado(concluido, ator.Id, agora);
    }

    public void RemoverItemChecklist(Ator autor, Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("alterar o checklist do ticket");
        GarantirNaoFinalizado("alterar o checklist de");

        var item = _checklist.SingleOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("Item de checklist não encontrado.");

        _checklist.Remove(item);
        var ordenados = _checklist.OrderBy(i => i.Ordem).ToList();
        for (var i = 0; i < ordenados.Count; i++)
        {
            ordenados[i].Reordenar(i);
        }
    }

    // ---------- Regras internas ----------

    private void ValidarNovosHorarios(DateTimeOffset inicio, DateTimeOffset? fim, DateTimeOffset agora)
    {
        if (inicio > agora)
        {
            throw new DomainException("O início não pode estar no futuro.");
        }

        if (Status == StatusTicket.Concluido && fim is null)
        {
            throw new DomainException("Informe o fim para um ticket concluído.");
        }

        if (Status != StatusTicket.Concluido && fim is not null)
        {
            throw new DomainException("O fim só pode ser informado em tickets concluídos.");
        }

        if (fim is { } f && (f < inicio || f > agora))
        {
            throw new DomainException("O fim deve estar entre o início e o momento atual.");
        }

        foreach (var impedimento in _impedimentos)
        {
            var fimImpedimento = impedimento.FimEm ?? agora;
            if (inicio > impedimento.InicioEm && inicio < fimImpedimento)
            {
                throw new DomainException("O início não pode cair dentro de um período de impedimento.");
            }

            if (fim is { } fimTicket && fimTicket < fimImpedimento)
            {
                throw new DomainException("O fim não pode ser anterior ao término de um impedimento.");
            }
        }

        foreach (var pausa in _pausas)
        {
            var fimPausa = pausa.FimEm ?? agora;
            if (inicio > pausa.InicioEm && inicio < fimPausa)
            {
                throw new DomainException("O início não pode cair dentro de um período de pausa.");
            }

            if (fim is { } fimTicket && fimTicket < fimPausa)
            {
                throw new DomainException("O fim não pode ser anterior ao término de uma pausa.");
            }
        }
    }

    private void GarantirResponsavel(Ator ator)
    {
        ArgumentNullException.ThrowIfNull(ator);
        if (ator.Id != ResponsavelId)
        {
            throw new DomainException("Somente o responsável pode executar este ticket.");
        }
    }

    private void GarantirStatus(string acao, params StatusTicket[] permitidos)
    {
        if (!permitidos.Contains(Status))
        {
            throw new DomainException($"Não é possível {acao} um ticket com status {Status}.");
        }
    }

    private void GarantirNaoFinalizado(string acao)
    {
        if (Finalizado)
        {
            throw new DomainException($"Não é possível {acao} um ticket {(Status == StatusTicket.Concluido ? "concluído" : "cancelado")}.");
        }
    }

    private void GarantirOrdemCronologica(DateTimeOffset agora)
    {
        // Usa o maior instante (e não o último da lista), pois a ordem de carga do banco não é garantida.
        if (_eventos.Count > 0 && agora < _eventos.Max(e => e.Em))
        {
            throw new DomainException("A ação não pode ser anterior ao último registro do ticket.");
        }
    }

    private static void GarantirPrazoFuturo(DateTimeOffset? prazo, DateTimeOffset agora)
    {
        if (prazo is { } p && p < agora)
        {
            throw new DomainException("O prazo não pode estar no passado.");
        }
    }

    private void EncerrarImpedimentoAberto(DateTimeOffset agora) =>
        _impedimentos.SingleOrDefault(i => i.EmAberto)?.Encerrar(agora);

    private void EncerrarPausaAberta(DateTimeOffset agora) =>
        _pausas.SingleOrDefault(p => p.EmAberto)?.Encerrar(agora);

    private void MudarStatus(StatusTicket novo, TipoEventoTicket tipo, Guid autorId, DateTimeOffset agora, string? motivo)
    {
        var antes = Dados(("Status", Status.ToString()));
        Status = novo;
        Registrar(tipo, autorId, agora, motivo, antes, Dados(("Status", Status.ToString())));
    }

    private void Registrar(
        TipoEventoTicket tipo,
        Guid? autorId,
        DateTimeOffset agora,
        string? motivo,
        IReadOnlyDictionary<string, string?> antes,
        IReadOnlyDictionary<string, string?> depois)
    {
        GarantirOrdemCronologica(agora);
        _eventos.Add(new EventoTicket(tipo, autorId, agora, motivo, antes, depois));
    }

    private Dictionary<string, string?> Retrato() => Dados(
        ("Titulo", Titulo),
        ("Descricao", Descricao),
        ("Prioridade", Prioridade.ToString()),
        ("Periodicidade", Periodicidade.ToString()),
        ("Prazo", Formatar(Prazo)),
        ("TempoEstimadoMinutos", Formatar(TempoEstimadoMinutos)),
        ("FilialId", Formatar(FilialId)),
        ("ResponsavelId", Formatar(ResponsavelId)));

    private static void Comparar(string campo, string? atual, string? novo, Dictionary<string, string?> antes, Dictionary<string, string?> depois)
    {
        if (!string.Equals(atual, novo, StringComparison.Ordinal))
        {
            antes[campo] = atual;
            depois[campo] = novo;
        }
    }

    private static Dictionary<string, string?> Dados(params (string Chave, string? Valor)[] pares) =>
        pares.ToDictionary(p => p.Chave, p => p.Valor);

    private static string? Formatar(DateTimeOffset? valor) => valor?.ToString("O", CultureInfo.InvariantCulture);

    private static string? Formatar(int? valor) => valor?.ToString(CultureInfo.InvariantCulture);

    private static string Formatar(Guid valor) => valor.ToString("D", CultureInfo.InvariantCulture);

    private static Periodicidade PeriodicidadeDe(Frequencia frequencia) => frequencia switch
    {
        Frequencia.Diaria => Periodicidade.Diario,
        Frequencia.Semanal => Periodicidade.Semanal,
        Frequencia.Mensal => Periodicidade.Mensal,
        _ => throw new ArgumentOutOfRangeException(nameof(frequencia), frequencia, "Frequência inválida."),
    };
}
