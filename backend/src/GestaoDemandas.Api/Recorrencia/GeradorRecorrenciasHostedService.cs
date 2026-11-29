using GestaoDemandas.Application.Recorrencia;

namespace GestaoDemandas.Api.Recorrencia;

/// <summary>
/// Executa o gerador ao iniciar e depois a cada <see cref="OpcoesRecorrencia.IntervaloMinutos"/>.
/// No Render Free o serviço "dorme": ao acordar, a primeira execução recupera os períodos perdidos.
/// </summary>
internal sealed partial class GeradorRecorrenciasHostedService(
    IServiceScopeFactory escopos,
    OpcoesRecorrencia opcoes,
    TimeProvider tempo,
    ILogger<GeradorRecorrenciasHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!opcoes.Habilitado)
        {
            LogDesabilitado(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(opcoes.IntervaloMinutos), tempo);
        do
        {
            await ExecutarAsync(stoppingToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task ExecutarAsync(CancellationToken ct)
    {
        try
        {
            await using var escopo = escopos.CreateAsyncScope();
            var resultado = await escopo.ServiceProvider.GetRequiredService<ServicoGeracaoRecorrente>().GerarPendentesAsync(ct).ConfigureAwait(false);
            LogExecucao(logger, resultado.ModelosAvaliados, resultado.TicketsGerados, resultado.ModelosIgnorados);
            foreach (var aviso in resultado.Avisos)
            {
                LogAviso(logger, aviso);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Encerramento da aplicação.
        }
#pragma warning disable CA1031 // Um erro numa execução não pode derrubar o serviço; a próxima tenta de novo.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFalha(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Gerador de recorrências desabilitado (Recorrencia:Habilitado=false).")]
    private static partial void LogDesabilitado(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Recorrências: {Modelos} modelos avaliados, {Gerados} tickets gerados, {Ignorados} ignorados.")]
    private static partial void LogExecucao(ILogger logger, int modelos, int gerados, int ignorados);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recorrências: {Aviso}")]
    private static partial void LogAviso(ILogger logger, string aviso);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao gerar recorrências; nova tentativa na próxima execução.")]
    private static partial void LogFalha(ILogger logger, Exception ex);
}
