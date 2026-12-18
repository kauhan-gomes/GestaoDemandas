using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Application.Usuarios;

public sealed record UsuarioDto(
    Guid Id,
    string Nome,
    string Email,
    Papel Papel,
    Guid? FilialId,
    bool Ativo,
    bool DeveTrocarSenha);

public sealed record NovoUsuario(string Nome, string Email, Papel Papel, Guid? FilialId, string SenhaInicial);

public sealed record AlteracaoUsuario(string Nome, Guid? FilialId);

public sealed record CargaUsuarioDto(
    Guid UsuarioId,
    int EmExecucao,
    int Pausados,
    int NaFila,
    int Atrasados,
    int MinutosEstimadosPendentes);

/// <summary>Gestão de usuários (somente a gestora).</summary>
public interface IServicoUsuarios
{
    Task<IReadOnlyList<UsuarioDto>> ListarAsync(Guid? filialId, bool? ativo, CancellationToken ct);

    Task<IReadOnlyList<CargaUsuarioDto>> ListarCargaAsync(CancellationToken ct);

    Task<UsuarioDto> ObterAsync(Guid id, CancellationToken ct);

    Task<UsuarioDto> CriarAsync(Ator autor, NovoUsuario dados, CancellationToken ct);

    Task<UsuarioDto> AlterarAsync(Ator autor, Guid id, AlteracaoUsuario dados, CancellationToken ct);

    Task DesativarAsync(Ator autor, Guid id, CancellationToken ct);

    Task AtivarAsync(Ator autor, Guid id, CancellationToken ct);

    Task RedefinirSenhaAsync(Ator autor, Guid id, string novaSenha, CancellationToken ct);
}
