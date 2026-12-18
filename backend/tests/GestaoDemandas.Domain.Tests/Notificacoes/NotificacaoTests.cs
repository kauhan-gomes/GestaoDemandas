using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Notificacoes;
using Shouldly;

namespace GestaoDemandas.Domain.Tests.Notificacoes;

public sealed class NotificacaoTests
{
    private static readonly DateTimeOffset Base = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CriaNotificacaoValidaEMarcaComoLidaDeFormaIdempotente()
    {
        var destinatario = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();

        var notificacao = Notificacao.Criar(
            destinatario,
            TipoNotificacao.ImpedimentoSinalizado,
            "  Impedimento em TK-000001  ",
            "  Sistema indisponível  ",
            ticketId,
            Base);

        notificacao.Titulo.ShouldBe("Impedimento em TK-000001");
        notificacao.Mensagem.ShouldBe("Sistema indisponível");
        notificacao.TicketId.ShouldBe(ticketId);
        notificacao.Lida.ShouldBeFalse();

        notificacao.MarcarComoLida(destinatario, Base.AddMinutes(3));
        notificacao.Lida.ShouldBeTrue();
        notificacao.LidaEm.ShouldBe(Base.AddMinutes(3));

        // Segunda chamada mantém o instante original de leitura.
        notificacao.MarcarComoLida(destinatario, Base.AddMinutes(10));
        notificacao.LidaEm.ShouldBe(Base.AddMinutes(3));
    }

    [Fact]
    public void ImpedeOutroUsuarioDeMarcarNotificacaoAlheiaERejeitaDadosInvalidos()
    {
        var destinatario = Guid.CreateVersion7();
        var outro = Guid.CreateVersion7();
        var notificacao = Notificacao.Criar(destinatario, TipoNotificacao.TicketAtribuido, "Nova demanda", "Conferir caixa", null, Base);

        Should.Throw<DomainException>(() => notificacao.MarcarComoLida(outro, Base.AddMinutes(1)));
        Should.Throw<DomainException>(() => Notificacao.Criar(Guid.Empty, TipoNotificacao.TicketAtribuido, "T", "M", null, Base));
        Should.Throw<DomainException>(() => Notificacao.Criar(destinatario, TipoNotificacao.TicketAtribuido, "   ", "M", null, Base));
        Should.Throw<DomainException>(() => Notificacao.Criar(destinatario, TipoNotificacao.TicketAtribuido, "T", "   ", null, Base));
    }
}
