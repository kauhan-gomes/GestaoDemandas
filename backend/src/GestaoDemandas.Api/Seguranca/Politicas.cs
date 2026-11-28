using System.Security.Claims;
using GestaoDemandas.Domain.Comum;
using Microsoft.AspNetCore.Authorization;

namespace GestaoDemandas.Api.Seguranca;

public static class Politicas
{
    /// <summary>Autenticado e com senha definitiva (padrão de todos os endpoints).</summary>
    public const string SenhaDefinitiva = nameof(SenhaDefinitiva);

    /// <summary>Somente a gestora (com senha definitiva).</summary>
    public const string Gestora = nameof(Gestora);

    /// <summary>Autenticado, mesmo com senha provisória (troca de senha e dados próprios).</summary>
    public const string PermiteSenhaProvisoria = nameof(PermiteSenhaProvisoria);

    public const string ClaimSenhaProvisoria = "senha_provisoria";

    public static void Configurar(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var senhaDefinitiva = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(c => !c.User.HasClaim(ClaimSenhaProvisoria, "true"))
            .Build();

        options.DefaultPolicy = senhaDefinitiva;
        options.FallbackPolicy = senhaDefinitiva; // tudo exige login, salvo [AllowAnonymous]
        options.AddPolicy(SenhaDefinitiva, senhaDefinitiva);
        options.AddPolicy(Gestora, b => b.Combine(senhaDefinitiva).RequireRole(nameof(Papel.Gestora)));
        options.AddPolicy(PermiteSenhaProvisoria, b => b.RequireAuthenticatedUser());
    }
}

public static class UsuarioAutenticadoExtensions
{
    public static Guid IdUsuario(this ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        return Guid.Parse(usuario.FindFirstValue("sub") ?? throw new InvalidOperationException("Token sem 'sub'."));
    }

    /// <summary>Monta o ator de domínio a partir do token validado.</summary>
    public static Ator ParaAtor(this ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        var papel = Enum.Parse<Papel>(usuario.FindFirstValue("role") ?? throw new InvalidOperationException("Token sem 'role'."));
        return new Ator(usuario.IdUsuario(), papel);
    }
}
