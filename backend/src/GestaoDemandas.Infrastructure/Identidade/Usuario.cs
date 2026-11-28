using GestaoDemandas.Domain.Comum;
using Microsoft.AspNetCore.Identity;

namespace GestaoDemandas.Infrastructure.Identidade;

/// <summary>Usuário do sistema (ASP.NET Core Identity). O e-mail é o login.</summary>
public sealed class Usuario : IdentityUser<Guid>
{
    public const int TamanhoMaximoNome = 120;

    public string Nome { get; set; } = string.Empty;

    public Papel Papel { get; set; }

    /// <summary>Filial do funcionário; a gestora não tem filial.</summary>
    public Guid? FilialId { get; set; }

    public bool Ativo { get; set; } = true;

    /// <summary>Senha provisória: o usuário só acessa a troca de senha até defini-la.</summary>
    public bool DeveTrocarSenha { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
}

/// <summary>Refresh token rotativo. Só o hash SHA-256 é guardado.</summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid UsuarioId { get; set; }

    public string Hash { get; set; } = string.Empty;

    public DateTimeOffset CriadoEm { get; set; }

    public DateTimeOffset ExpiraEm { get; set; }

    public DateTimeOffset? RevogadoEm { get; set; }

    public Guid? SubstituidoPorId { get; set; }
}
