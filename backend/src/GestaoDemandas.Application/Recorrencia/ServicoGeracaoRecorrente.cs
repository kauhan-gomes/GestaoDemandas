using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Application.Modelos;
using GestaoDemandas.Application.Notificacoes;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Notificacoes;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Recorrencia;

/// <summary>Configuração do gerador (seção "Recorrencia").</summary>
public sealed class OpcoesRecorrencia
{
    public const string Secao = "Recorrencia";

    /// <summary>Liga o serviço em segundo plano.</summary>
    public bool Habilitado { get; set; } = true;

    /// <summary>Intervalo entre execuções automáticas.</summary>
    public int IntervaloMinutos { get; set; } = 15;

    /// <summary>Quantos dias para trás a recuperação alcança (ex.: servidor parado no plano gratuito).</summary>
    public int JanelaRecuperacaoDias { get; set; } = 31;
}

public sealed record ResultadoGeracao(int ModelosAvaliados, int TicketsGerados, int ModelosIgnorados, IReadOnlyList<string> Avisos);

/// <summary>
/// Gera os tickets devidos pelos modelos recorrentes ativos. Idempotente: pode rodar a qualquer momento,
/// várias vezes e em paralelo, sem duplicar (chave de período + índice único no banco). Recupera períodos
/// perdidos dentro da janela configurada e nunca gera antes do início do expediente do dia.
/// </summary>
public sealed class ServicoGeracaoRecorrente(
    IRepositorioModelos modelos,
    IRepositorioFiliais filiais,
    IRepositorioTickets tickets,
    ServicoNotificacoes notificacoes,
    IPublicadorTempoReal publicador,
    IConsultaPessoas pessoas,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    OpcoesRecorrencia opcoes,
    TimeProvider tempo)
{
    public async Task<ResultadoGeracao> GerarPendentesAsync(CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        var agora = tempo.GetUtcNow();
        var ativos = await modelos.ListarAsync(null, null, ativo: true, ct).ConfigureAwait(false);
        var calendarios = new Dictionary<Guid, CalendarioFilial>();
        var avisos = new List<string>();
        var gerados = 0;
        var ignorados = 0;

        foreach (var modelo in ativos)
        {
            ct.ThrowIfCancellationRequested();

            var responsavel = await pessoas.ResponsavelAsync(modelo.ResponsavelId, ct).ConfigureAwait(false);
            if (responsavel is not { Ativo: true, Papel: Papel.Funcionario, FilialAtiva: true })
            {
                ignorados++;
                avisos.Add($"Modelo \"{modelo.Titulo}\" ({modelo.Id}) ignorado: responsável inativo ou filial desativada.");
                continue;
            }

            if (!calendarios.TryGetValue(modelo.FilialId, out var calendario))
            {
                var filial = await filiais.ObterAsync(modelo.FilialId, ct).ConfigureAwait(false);
                if (filial is null)
                {
                    ignorados++;
                    continue;
                }

                calendario = filial.Calendario();
                calendarios[modelo.FilialId] = calendario;
            }

            var novos = await GerarDoModeloAsync(modelo, calendario, agora, ct).ConfigureAwait(false);
            if (novos.Count == 0)
            {
                continue;
            }

            try
            {
                await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
                gerados += novos.Count;
                foreach (var ticket in novos)
                {
                    await publicador.PublicarTicketAlteradoAsync(ticket.Id, [ticket.ResponsavelId], ct).ConfigureAwait(false);
                }

                await publicador.PublicarNotificacoesAsync([modelo.ResponsavelId], ct).ConfigureAwait(false);
            }
            catch (ConflitoException)
            {
                // Outro processo gerou ao mesmo tempo: o índice único impediu a duplicata. Segue com o próximo.
                unidadeDeTrabalho.DescartarAlteracoes();
                calendarios.Clear();
                avisos.Add($"Modelo \"{modelo.Titulo}\" ({modelo.Id}): geração concorrente detectada; nada foi duplicado.");
            }
        }

        return new ResultadoGeracao(ativos.Count, gerados, ignorados, avisos);
    }

    private async Task<List<Ticket>> GerarDoModeloAsync(ModeloRecorrente modelo, CalendarioFilial calendario, DateTimeOffset agora, CancellationToken ct)
    {
        var hoje = calendario.DataLocal(agora);
        var de = Maior(calendario.DataLocal(modelo.CriadoEm), hoje.AddDays(-opcoes.JanelaRecuperacaoDias));
        if (de > hoje)
        {
            return [];
        }

        var devidas = modelo.OcorrenciasDevidas(calendario, de, hoje)
            .Where(o => o.InstanteGeracao <= agora)
            .ToList();
        if (devidas.Count == 0)
        {
            return [];
        }

        var existentes = await tickets.ChavesGeradasAsync(modelo.Id, devidas.Select(o => o.ChavePeriodo).ToList(), ct).ConfigureAwait(false);
        var novos = devidas
            .Where(o => !existentes.Contains(o.ChavePeriodo))
            .Select(o => Ticket.GerarDeModelo(modelo, o, calendario, agora))
            .ToList();

        foreach (var ticket in novos)
        {
            tickets.Adicionar(ticket);
            notificacoes.EnfileirarParaUsuario(
                ticket.ResponsavelId,
                null,
                TipoNotificacao.TicketAtribuido,
                "Nova demanda recorrente gerada",
                $"{ticket.Titulo} ({ticket.ChavePeriodo})",
                ticket.Id,
                agora);
        }

        return novos;
    }

    private static DateOnly Maior(DateOnly a, DateOnly b) => a > b ? a : b;
}
