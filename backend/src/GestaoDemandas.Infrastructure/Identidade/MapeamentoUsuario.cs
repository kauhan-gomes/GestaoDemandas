using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Usuarios;
using Microsoft.AspNetCore.Identity;

namespace GestaoDemandas.Infrastructure.Identidade;

internal static class MapeamentoUsuario
{
    public static UsuarioDto ParaDto(this Usuario u) =>
        new(u.Id, u.Nome, u.Email ?? string.Empty, u.Papel, u.FilialId, u.Ativo, u.DeveTrocarSenha);

    /// <summary>Converte erros do Identity em exceções da aplicação (409 para duplicidade, 400 para o resto).</summary>
    public static void GarantirSucesso(this IdentityResult resultado, string campoSenha)
    {
        if (resultado.Succeeded)
        {
            return;
        }

        var duplicado = resultado.Errors.FirstOrDefault(e => e.Code is "DuplicateEmail" or "DuplicateUserName");
        if (duplicado is not null)
        {
            throw new ConflitoException(duplicado.Description);
        }

        var erros = resultado.Errors
            .GroupBy(e => e.Code switch
            {
                "InvalidEmail" or "InvalidUserName" => "email",
                "PasswordMismatch" => "senhaAtual",
                _ => campoSenha,
            })
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        throw new ValidacaoException(erros);
    }
}
