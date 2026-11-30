using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Domain.Tests.Tickets;

/// <summary>Atores e instantes reais reutilizados nos testes de Ticket (objetos de domínio, não mocks).</summary>
internal static class Cenario
{
    public static readonly Guid FilialA = Guid.Parse("0f1c3a52-0000-4000-8000-00000000000a");
    public static readonly Guid FilialB = Guid.Parse("0f1c3a52-0000-4000-8000-00000000000b");

    public static readonly Ator Gestora = new(Guid.Parse("6e6e0000-0000-4000-8000-000000000001"), Papel.Gestora);
    public static readonly Ator Executor = new(Guid.Parse("6e6e0000-0000-4000-8000-000000000002"), Papel.Funcionario);
    public static readonly Ator OutroExecutor = new(Guid.Parse("6e6e0000-0000-4000-8000-000000000003"), Papel.Funcionario);

    /// <summary>Segunda, 30/11/2026, 09:00 em São Paulo (12:00 UTC).</summary>
    public static readonly DateTimeOffset Agora = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    public static DateTimeOffset Mais(TimeSpan delta) => Agora + delta;

    public static Ticket NovoAvulso(DateTimeOffset? prazo = null, Ator? responsavel = null) =>
        Ticket.CriarAvulso(
            new DadosTicket("Conferir caixa", "Conferência diária do caixa", Prioridade.Alta, Periodicidade.Avulso, prazo),
            FilialA,
            (responsavel ?? Executor).Id,
            Gestora,
            Agora);

    public static Ticket EmAndamento()
    {
        var t = NovoAvulso();
        t.Iniciar(Executor, Mais(TimeSpan.FromMinutes(10)));
        return t;
    }

    public const string ResolucaoPadrao = "Conferência realizada e lançada no sistema sem divergências.";

    public static Ticket Concluido()
    {
        var t = EmAndamento();
        t.Finalizar(Executor, ResolucaoPadrao, Mais(TimeSpan.FromMinutes(40)));
        return t;
    }
}
