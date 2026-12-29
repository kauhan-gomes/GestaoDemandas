using Kauhan.Backend.Application;

namespace GestaoDemandas.Application.Comum;

/// <summary>Recurso inexistente ou fora do alcance do usuário (HTTP 404).</summary>
public sealed class NaoEncontradoException(string mensagem) : NotFoundAppException(mensagem);

/// <summary>Conflito com o estado atual, como duplicidade ou alteração concorrente (HTTP 409).</summary>
public sealed class ConflitoException : ConflictAppException
{
    public ConflitoException()
    {
    }

    public ConflitoException(string mensagem)
        : base(mensagem)
    {
    }

    public ConflitoException(string mensagem, Exception interna)
        : base(mensagem, interna)
    {
    }
}

/// <summary>Credenciais ou sessão inválidas (HTTP 401). A mensagem é sempre genérica.</summary>
public sealed class NaoAutenticadoException(string mensagem) : UnauthorizedAppException(mensagem);

/// <summary>Dados de entrada inválidos, com erros por campo (HTTP 400).</summary>
public sealed class ValidacaoException(IReadOnlyDictionary<string, string[]> erros)
    : ValidationAppException(erros, "Um ou mais campos são inválidos.")
{
    public IReadOnlyDictionary<string, string[]> Erros => Errors;
}
