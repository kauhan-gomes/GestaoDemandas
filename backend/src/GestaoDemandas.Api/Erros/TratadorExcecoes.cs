using GestaoDemandas.Application.Comum;
using GestaoDemandas.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GestaoDemandas.Api.Erros;

/// <summary>
/// Converte exceções em ProblemDetails (RFC 9457). Mensagens de regra de negócio são seguras
/// para exibir; erros inesperados viram 500 genérico, sem detalhes internos.
/// </summary>
internal sealed partial class TratadorExcecoes(IProblemDetailsService problemDetails, ILogger<TratadorExcecoes> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problema = exception switch
        {
            ValidacaoException v => new ValidationProblemDetails(v.Erros.ToDictionary(e => e.Key, e => e.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Dados inválidos.",
            },
            DomainException d => Criar(StatusCodes.Status422UnprocessableEntity, "Regra de negócio violada.", d.Message),
            NaoEncontradoException n => Criar(StatusCodes.Status404NotFound, "Não encontrado.", n.Message),
            ConflitoException c => Criar(StatusCodes.Status409Conflict, "Conflito.", c.Message),
            DbUpdateConcurrencyException => Criar(StatusCodes.Status409Conflict, "Conflito.",
                "O registro foi alterado por outra pessoa. Recarregue e tente novamente."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                Criar(StatusCodes.Status409Conflict, "Conflito.", "Já existe um registro com estes dados."),
            NaoAutenticadoException a => Criar(StatusCodes.Status401Unauthorized, "Não autenticado.", a.Message),
            _ => Criar(StatusCodes.Status500InternalServerError, "Erro inesperado.", "Ocorreu um erro inesperado. Tente novamente."),
        };

        if (problema.Status == StatusCodes.Status500InternalServerError)
        {
            LogErroInesperado(logger, exception);
        }

        httpContext.Response.StatusCode = problema.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problema,
            Exception = exception,
        }).ConfigureAwait(false);
    }

    private static ProblemDetails Criar(int status, string titulo, string detalhe) =>
        new() { Status = status, Title = titulo, Detail = detalhe };

    [LoggerMessage(Level = LogLevel.Error, Message = "Erro inesperado ao processar a requisição.")]
    private static partial void LogErroInesperado(ILogger logger, Exception exception);
}
