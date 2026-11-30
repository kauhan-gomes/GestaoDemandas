using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Tickets;

/// <summary>
/// Matriz completa (regressão + multissituacional): cada status × cada ação × cada ator.
/// A tabela de permissões abaixo é a especificação; qualquer mudança de comportamento quebra este teste.
/// Também verifica que uma ação recusada não altera o ticket nem gera evento (atomicidade).
/// </summary>
public sealed class MatrizTicketTests
{
    public enum Acao
    {
        Iniciar,
        Finalizar,
        SinalizarImpedimento,
        Retomar,
        AjustarHorarios,
        Editar,
        Reatribuir,
        Cancelar,
        Reabrir,
    }

    public enum Quem
    {
        Responsavel,
        OutroFuncionario,
        Gestora,
    }

    private static readonly DateTimeOffset Momento = Agora.AddHours(2);

    /// <summary>Especificação: em quais status cada ação é permitida (para o ator autorizado).</summary>
    private static readonly Dictionary<Acao, StatusTicket[]> StatusPermitidos = new()
    {
        [Acao.Iniciar] = [StatusTicket.Aberto],
        [Acao.Finalizar] = [StatusTicket.EmAndamento],
        [Acao.SinalizarImpedimento] = [StatusTicket.Aberto, StatusTicket.EmAndamento],
        [Acao.Retomar] = [StatusTicket.EmImpedimento],
        [Acao.AjustarHorarios] = [StatusTicket.EmAndamento, StatusTicket.EmImpedimento, StatusTicket.Concluido],
        [Acao.Editar] = [StatusTicket.Aberto, StatusTicket.EmAndamento, StatusTicket.EmImpedimento],
        [Acao.Reatribuir] = [StatusTicket.Aberto, StatusTicket.EmAndamento, StatusTicket.EmImpedimento],
        [Acao.Cancelar] = [StatusTicket.Aberto, StatusTicket.EmAndamento, StatusTicket.EmImpedimento],
        [Acao.Reabrir] = [StatusTicket.Concluido],
    };

    /// <summary>Especificação: quem pode executar cada ação.</summary>
    private static Quem AtorAutorizado(Acao acao) => acao switch
    {
        Acao.Iniciar or Acao.Finalizar or Acao.SinalizarImpedimento or Acao.Retomar or Acao.AjustarHorarios => Quem.Responsavel,
        _ => Quem.Gestora,
    };

    private static StatusTicket StatusEsperadoApos(Acao acao, StatusTicket antes) => acao switch
    {
        Acao.Iniciar => StatusTicket.EmAndamento,
        Acao.Finalizar => StatusTicket.Concluido,
        Acao.SinalizarImpedimento => StatusTicket.EmImpedimento,
        Acao.Retomar => StatusTicket.EmAndamento, // os tickets em impedimento da matriz já foram iniciados
        Acao.Cancelar => StatusTicket.Cancelado,
        Acao.Reabrir => StatusTicket.EmAndamento,
        _ => antes,
    };

    public static TheoryData<StatusTicket, Acao, Quem> TodasAsCombinacoes()
    {
        var dados = new TheoryData<StatusTicket, Acao, Quem>();
        foreach (var status in Enum.GetValues<StatusTicket>())
        {
            foreach (var acao in Enum.GetValues<Acao>())
            {
                foreach (var quem in Enum.GetValues<Quem>())
                {
                    dados.Add(status, acao, quem);
                }
            }
        }

        return dados;
    }

    [Theory]
    [MemberData(nameof(TodasAsCombinacoes))]
    public void CadaCombinacaoSegueAEspecificacao(StatusTicket status, Acao acao, Quem quem)
    {
        var ticket = TicketNoStatus(status);
        var permitido = AtorAutorizado(acao) == quem && StatusPermitidos[acao].Contains(status);
        var eventosAntes = ticket.Eventos.Count;
        var retratoAntes = Retrato(ticket);

        var executar = () => Executar(ticket, acao, Ator(quem));

        if (permitido)
        {
            executar();
            ticket.Status.ShouldBe(StatusEsperadoApos(acao, status));
            ticket.Eventos.Count.ShouldBe(eventosAntes + 1, "toda ação permitida gera exatamente um evento de auditoria");
            ticket.Eventos.Max(e => e.Em).ShouldBe(Momento);
        }
        else
        {
            Should.Throw<DomainException>(executar);
            ticket.Eventos.Count.ShouldBe(eventosAntes, "ação recusada não gera evento");
            Retrato(ticket).ShouldBe(retratoAntes, "ação recusada não altera o ticket");
        }
    }

    /// <summary>Todas as combinações (status, ação) permitidas para o ator autorizado.</summary>
    public static TheoryData<StatusTicket, Acao> CombinacoesPermitidas()
    {
        var dados = new TheoryData<StatusTicket, Acao>();
        foreach (var (acao, statuses) in StatusPermitidos)
        {
            foreach (var status in statuses)
            {
                dados.Add(status, acao);
            }
        }

        return dados;
    }

    /// <summary>Ação permitida, mas com instante anterior ao último registro: deve falhar sem alterar nada.</summary>
    [Theory]
    [MemberData(nameof(CombinacoesPermitidas))]
    public void AcaoComInstanteRetroativoNaoAlteraOTicket(StatusTicket status, Acao acao)
    {
        var ticket = TicketNoStatus(status);
        var ultimoRegistro = ticket.Eventos.Max(e => e.Em);
        var retratoAntes = Retrato(ticket);
        var eventosAntes = ticket.Eventos.Count;

        Should.Throw<DomainException>(() => Executar(ticket, acao, Ator(AtorAutorizado(acao)), ultimoRegistro.AddSeconds(-1)));

        ticket.Eventos.Count.ShouldBe(eventosAntes);
        Retrato(ticket).ShouldBe(retratoAntes);
    }

    private static Ticket TicketNoStatus(StatusTicket status)
    {
        var t = NovoAvulso(prazo: Agora.AddDays(3));
        var passo = Agora;
        DateTimeOffset Proximo() => passo = passo.AddMinutes(5);

        switch (status)
        {
            case StatusTicket.Aberto:
                break;
            case StatusTicket.EmAndamento:
                t.Iniciar(Executor, Proximo());
                break;
            case StatusTicket.EmImpedimento:
                t.Iniciar(Executor, Proximo());
                t.SinalizarImpedimento(Executor, "Aguardando material", Proximo());
                break;
            case StatusTicket.Concluido:
                t.Iniciar(Executor, Proximo());
                t.Finalizar(Executor, ResolucaoPadrao, Proximo());
                break;
            case StatusTicket.Cancelado:
                t.Cancelar(Gestora, "Demanda duplicada", Proximo());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        t.Status.ShouldBe(status);
        return t;
    }

    private static Ator Ator(Quem quem) => quem switch
    {
        Quem.Responsavel => Executor,
        Quem.OutroFuncionario => OutroExecutor,
        _ => Gestora,
    };

    private static void Executar(Ticket t, Acao acao, Ator ator, DateTimeOffset? quando = null)
    {
        var agora = quando ?? Momento;
        switch (acao)
        {
            case Acao.Iniciar: t.Iniciar(ator, agora); break;
            case Acao.Finalizar: t.Finalizar(ator, ResolucaoPadrao, agora); break;
            case Acao.SinalizarImpedimento: t.SinalizarImpedimento(ator, "Aguardando cliente", agora); break;
            case Acao.Retomar: t.Retomar(ator, agora); break;
            case Acao.AjustarHorarios:
                t.AjustarHorarios(ator, Agora.AddMinutes(1), t.Status == StatusTicket.Concluido ? agora : null, "Horário real", agora);
                break;
            case Acao.Editar:
                t.Editar(ator, new DadosTicket("Novo título", "Nova descrição", Prioridade.Urgente, Periodicidade.Avulso, Agora.AddDays(5)), agora);
                break;
            case Acao.Reatribuir: t.Reatribuir(ator, Guid.Parse("6e6e0000-0000-4000-8000-000000000099"), FilialB, agora); break;
            case Acao.Cancelar: t.Cancelar(ator, "Não é mais necessário", agora); break;
            case Acao.Reabrir: t.Reabrir(ator, "Refazer", agora); break;
            default: throw new ArgumentOutOfRangeException(nameof(acao));
        }
    }

    private static string Retrato(Ticket t) =>
        string.Join('|', t.Status, t.Titulo, t.Descricao, t.Resolucao, t.Prioridade, t.Prazo?.ToString("O"), t.ResponsavelId, t.FilialId,
            t.IniciadoEm?.ToString("O"), t.FinalizadoEm?.ToString("O"), t.Impedimentos.Count, t.Comentarios.Count,
            string.Join(',', t.Impedimentos.Select(i => i.FimEm?.ToString("O"))));
}
