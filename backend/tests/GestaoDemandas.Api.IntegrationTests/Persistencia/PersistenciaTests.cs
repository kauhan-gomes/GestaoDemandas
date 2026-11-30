using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace GestaoDemandas.Api.IntegrationTests.Persistencia;

/// <summary>Persistência dos agregados no PostgreSQL real (ida e volta, restrições e concorrência).</summary>
[Collection(ColecaoBanco.Nome)]
public sealed class PersistenciaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private static readonly Ator Gestora = new(Guid.Parse("6e6e0000-0000-4000-8000-000000000001"), Papel.Gestora);
    private static readonly Ator Executor = new(Guid.Parse("6e6e0000-0000-4000-8000-000000000002"), Papel.Funcionario);
    private static readonly DateTimeOffset Agora = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeOnly Oito = new(8, 0);
    private static readonly TimeOnly Doze = new(12, 0);
    private static readonly TimeOnly Dezoito = new(18, 0);

    private static CancellationToken Ct => CancellationToken.None;

    public async Task InitializeAsync()
    {
        await banco.LimparAsync();
        await banco.CriarUsuarioAsync(Executor.Id, Papel.Funcionario);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Expediente[] SegundaASabado() =>
    [
        new(DayOfWeek.Monday, Oito, Dezoito),
        new(DayOfWeek.Tuesday, Oito, Dezoito),
        new(DayOfWeek.Wednesday, Oito, Dezoito),
        new(DayOfWeek.Thursday, Oito, Dezoito),
        new(DayOfWeek.Friday, Oito, Dezoito),
        new(DayOfWeek.Saturday, Oito, Doze),
    ];

    private async Task<Filial> SalvarFilialAsync(string nome = "Filial Centro")
    {
        var filial = Filial.Criar(Gestora, nome, "America/Sao_Paulo", SegundaASabado(), Agora);
        await using var db = banco.NovoContexto();
        db.Filiais.Add(filial);
        await db.SaveChangesAsync(Ct);
        return filial;
    }

    private async Task<Ticket> SalvarTicketAsync(Guid filialId, DateTimeOffset? prazo = null)
    {
        var ticket = Ticket.CriarAvulso(
            new DadosTicket("Conferir caixa", "Conferência diária", Prioridade.Alta, Periodicidade.Avulso, prazo),
            filialId, Executor.Id, Gestora, Agora);
        await using var db = banco.NovoContexto();
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(Ct);
        return ticket;
    }

    [Fact]
    public async Task FilialPersisteExpedienteComSabadoEDatasSemExpediente()
    {
        var filial = Filial.Criar(Gestora, "Filial Norte", "America/Sao_Paulo", SegundaASabado(), Agora);
        filial.AdicionarDataSemExpediente(Gestora, new DateOnly(2026, 12, 25), "Natal");
        await using (var db = banco.NovoContexto())
        {
            db.Filiais.Add(filial);
            await db.SaveChangesAsync(Ct);
        }

        await using var leitura = banco.NovoContexto();
        var carregada = await leitura.Filiais.SingleAsync(f => f.Id == filial.Id, Ct);

        carregada.Nome.ShouldBe("Filial Norte");
        carregada.Expedientes.Count.ShouldBe(6);
        carregada.Expedientes.Single(e => e.Dia == DayOfWeek.Saturday).Fim.ShouldBe(Doze);
        carregada.DatasSemExpediente.ShouldHaveSingleItem().Descricao.ShouldBe("Natal");
        var calendario = carregada.Calendario();
        calendario.EhDiaUtil(new DateOnly(2026, 11, 28)).ShouldBeTrue();  // sábado
        calendario.EhDiaUtil(new DateOnly(2026, 12, 25)).ShouldBeFalse(); // Natal
    }

    [Fact]
    public async Task AlteracaoDoExpedienteEhPersistida()
    {
        var filial = await SalvarFilialAsync();

        await using (var db = banco.NovoContexto())
        {
            var f = await db.Filiais.SingleAsync(x => x.Id == filial.Id, Ct);
            f.DefinirExpediente(Gestora, [new Expediente(DayOfWeek.Monday, Oito, Doze)]);
            f.AdicionarDataSemExpediente(Gestora, new DateOnly(2027, 1, 1), "Ano Novo");
            await db.SaveChangesAsync(Ct);
        }

        await using var leitura = banco.NovoContexto();
        var carregada = await leitura.Filiais.SingleAsync(x => x.Id == filial.Id, Ct);
        carregada.Expedientes.ShouldHaveSingleItem().Dia.ShouldBe(DayOfWeek.Monday);
        carregada.DatasSemExpediente.ShouldHaveSingleItem().Data.ShouldBe(new DateOnly(2027, 1, 1));
    }

    [Fact]
    public async Task NomeDeFilialEhUnico()
    {
        await SalvarFilialAsync("Filial Única");

        var erro = await Should.ThrowAsync<DbUpdateException>(() => SalvarFilialAsync("Filial Única"));

        erro.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task TicketsRecebemNumeroSequencialDoBanco()
    {
        var filial = await SalvarFilialAsync();

        var primeiro = await SalvarTicketAsync(filial.Id);
        var segundo = await SalvarTicketAsync(filial.Id);

        primeiro.Numero.ShouldBeGreaterThan(0);
        segundo.Numero.ShouldBe(primeiro.Numero + 1);
    }

    [Fact]
    public async Task TicketPersisteDadosPrazoEmUtcEEventoDeCriacao()
    {
        var filial = await SalvarFilialAsync();
        var prazoLocal = filial.Calendario().ParaInstante(new DateOnly(2026, 12, 1), Dezoito); // offset -03:00
        var ticket = await SalvarTicketAsync(filial.Id, prazoLocal);

        await using var leitura = banco.NovoContexto();
        var carregado = await leitura.Tickets.SingleAsync(t => t.Id == ticket.Id, Ct);

        carregado.Titulo.ShouldBe("Conferir caixa");
        carregado.Status.ShouldBe(StatusTicket.Aberto);
        carregado.Prioridade.ShouldBe(Prioridade.Alta);
        carregado.ResponsavelId.ShouldBe(Executor.Id);
        carregado.Prazo.ShouldBe(prazoLocal); // mesmo instante
        carregado.Prazo!.Value.Offset.ShouldBe(TimeSpan.Zero); // gravado/lido em UTC
        var evento = carregado.Eventos.ShouldHaveSingleItem();
        evento.Tipo.ShouldBe(TipoEventoTicket.Criado);
        evento.AutorId.ShouldBe(Gestora.Id);
        evento.Depois["Titulo"].ShouldBe("Conferir caixa");
    }

    [Fact]
    public async Task TransicoesImpedimentosEAuditoriaSaoPersistidosEmEtapas()
    {
        var filial = await SalvarFilialAsync();
        var ticket = await SalvarTicketAsync(filial.Id);

        // Cada ação em um contexto novo, como em requisições HTTP separadas.
        await AlterarTicketAsync(ticket.Id, t => t.Iniciar(Executor, Agora.AddMinutes(10)));
        await AlterarTicketAsync(ticket.Id, t => t.SinalizarImpedimento(Executor, "Aguardando fornecedor", Agora.AddMinutes(20)));
        await AlterarTicketAsync(ticket.Id, t => t.Retomar(Executor, Agora.AddMinutes(30)));
        await AlterarTicketAsync(ticket.Id, t => t.Comentar(Executor, "Conferindo último lote.", Agora.AddMinutes(35)));
        await AlterarTicketAsync(ticket.Id, t => t.Finalizar(Executor, "Todos os itens conferidos e lançados.", Agora.AddMinutes(40)));
        await AlterarTicketAsync(ticket.Id, t => t.AjustarHorarios(
            Executor, Agora.AddMinutes(5), Agora.AddMinutes(45), "Horário real", Agora.AddMinutes(50)));

        await using var leitura = banco.NovoContexto();
        var carregado = await leitura.Tickets.SingleAsync(t => t.Id == ticket.Id, Ct);

        carregado.Status.ShouldBe(StatusTicket.Concluido);
        carregado.IniciadoEm.ShouldBe(Agora.AddMinutes(5));
        carregado.FinalizadoEm.ShouldBe(Agora.AddMinutes(45));
        carregado.Resolucao.ShouldBe("Todos os itens conferidos e lançados.");
        carregado.Comentarios.ShouldHaveSingleItem().Texto.ShouldBe("Conferindo último lote.");
        var impedimento = carregado.Impedimentos.ShouldHaveSingleItem();
        impedimento.Motivo.ShouldBe("Aguardando fornecedor");
        impedimento.FimEm.ShouldBe(Agora.AddMinutes(30));
        carregado.Eventos.OrderBy(e => e.Em).Select(e => e.Tipo).ShouldBe(
        [
            TipoEventoTicket.Criado, TipoEventoTicket.Iniciado, TipoEventoTicket.ImpedimentoSinalizado,
            TipoEventoTicket.Retomado, TipoEventoTicket.Finalizado, TipoEventoTicket.HorariosAjustados,
        ]);
        var ajuste = carregado.Eventos.Single(e => e.Tipo == TipoEventoTicket.HorariosAjustados);
        ajuste.Motivo.ShouldBe("Horário real");
        ajuste.Antes["IniciadoEm"].ShouldBe(Agora.AddMinutes(10).ToString("O"));
    }

    [Fact]
    public async Task RegraDeOrdemCronologicaFuncionaAposRecarregarDoBanco()
    {
        var filial = await SalvarFilialAsync();
        var ticket = await SalvarTicketAsync(filial.Id);
        await AlterarTicketAsync(ticket.Id, t => t.Iniciar(Executor, Agora.AddMinutes(10)));

        await Should.ThrowAsync<DomainException>(() =>
            AlterarTicketAsync(ticket.Id, t => t.Finalizar(Executor, "Concluído antes do início", Agora.AddMinutes(5))));
    }

    [Fact]
    public async Task AlteracaoConcorrenteDoMesmoTicketEhDetectada()
    {
        var filial = await SalvarFilialAsync();
        var ticket = await SalvarTicketAsync(filial.Id);

        await using var sessaoA = banco.NovoContexto();
        await using var sessaoB = banco.NovoContexto();
        var ticketA = await sessaoA.Tickets.SingleAsync(t => t.Id == ticket.Id, Ct);
        var ticketB = await sessaoB.Tickets.SingleAsync(t => t.Id == ticket.Id, Ct);

        ticketA.Iniciar(Executor, Agora.AddMinutes(10));
        await sessaoA.SaveChangesAsync(Ct);

        ticketB.Cancelar(Gestora, "Cancelado em paralelo", Agora.AddMinutes(11));
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => sessaoB.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task ModeloRecorrentePersisteRegrasEGeraTicketUnicoPorPeriodo()
    {
        var filial = await SalvarFilialAsync();
        var modelo = ModeloRecorrente.Criar(
            new DadosModelo("Fechar caixa", null, Prioridade.Media,
                RegraRecorrencia.Semanal(DayOfWeek.Saturday, somenteDiasUteis: true),
                RegraPrazo.Relativo(1, new TimeOnly(17, 30), emDiasUteis: true),
                new DateOnly(2026, 11, 1), null),
            filial.Id, Executor.Id, Gestora, Agora);
        await using (var db = banco.NovoContexto())
        {
            db.ModelosRecorrentes.Add(modelo);
            await db.SaveChangesAsync(Ct);
        }

        await using var leitura = banco.NovoContexto();
        var carregado = await leitura.ModelosRecorrentes.SingleAsync(m => m.Id == modelo.Id, Ct);
        carregado.Regra.ShouldBe(RegraRecorrencia.Semanal(DayOfWeek.Saturday, true));
        carregado.RegraPrazo.ShouldBe(RegraPrazo.Relativo(1, new TimeOnly(17, 30), true));

        var calendario = (await leitura.Filiais.SingleAsync(f => f.Id == filial.Id, Ct)).Calendario();
        var ocorrencia = carregado.OcorrenciasDevidas(calendario, new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29)).ShouldHaveSingleItem();
        ocorrencia.DataGeracao.ShouldBe(new DateOnly(2026, 11, 28)); // a filial abre no sábado

        leitura.Tickets.Add(Ticket.GerarDeModelo(carregado, ocorrencia, calendario, Agora));
        await leitura.SaveChangesAsync(Ct);

        // Mesmo modelo + mesmo período: o índice único do banco impede a duplicata.
        await using var outra = banco.NovoContexto();
        outra.Tickets.Add(Ticket.GerarDeModelo(carregado, ocorrencia, calendario, Agora));
        var erro = await Should.ThrowAsync<DbUpdateException>(() => outra.SaveChangesAsync(Ct));
        erro.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task TicketComFilialInexistenteEhRejeitado()
    {
        var erro = await Should.ThrowAsync<DbUpdateException>(() => SalvarTicketAsync(Guid.NewGuid()));

        erro.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    private async Task AlterarTicketAsync(Guid id, Action<Ticket> acao)
    {
        await using var db = banco.NovoContexto();
        var ticket = await db.Tickets.SingleAsync(t => t.Id == id, Ct);
        acao(ticket);
        await db.SaveChangesAsync(Ct);
    }
}
