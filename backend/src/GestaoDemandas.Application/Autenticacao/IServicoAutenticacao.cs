using GestaoDemandas.Application.Usuarios;

namespace GestaoDemandas.Application.Autenticacao;

/// <summary>Sessão emitida no login/refresh: token de acesso curto + refresh token rotativo.</summary>
public sealed record Sessao(
    string TokenAcesso,
    DateTimeOffset TokenAcessoExpiraEm,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiraEm,
    UsuarioDto Usuario);

public interface IServicoAutenticacao
{
    Task<Sessao> EntrarAsync(string email, string senha, CancellationToken ct);

    /// <summary>Troca o refresh token por uma nova sessão. Reuso de token já usado revoga todas as sessões do usuário.</summary>
    Task<Sessao> RenovarAsync(string refreshToken, CancellationToken ct);

    Task SairAsync(string? refreshToken, CancellationToken ct);

    /// <summary>Troca a senha do próprio usuário, encerra as outras sessões e emite uma nova.</summary>
    Task<Sessao> TrocarSenhaAsync(Guid usuarioId, string senhaAtual, string novaSenha, CancellationToken ct);

    Task<UsuarioDto> ObterUsuarioAsync(Guid usuarioId, CancellationToken ct);
}
