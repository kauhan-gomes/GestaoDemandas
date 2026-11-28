using System.ComponentModel.DataAnnotations;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Autenticacao;
using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Usuarios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GestaoDemandas.Api.Controllers;

public sealed record EntrarRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(128)] string Senha);

public sealed record TrocarSenhaRequest(
    [Required, MaxLength(128)] string SenhaAtual,
    [Required, MaxLength(128)] string NovaSenha);

/// <summary>Resposta de sessão: o refresh token NUNCA vai no corpo, só no cookie HttpOnly.</summary>
public sealed record SessaoResponse(string TokenAcesso, DateTimeOffset TokenAcessoExpiraEm, UsuarioDto Usuario);

[ApiController]
[Route("api/auth")]
[EnableRateLimiting(LimitesRequisicao.Autenticacao)]
public sealed class AuthController(IServicoAutenticacao autenticacao) : ControllerBase
{
    public const string CookieRefresh = "gd_refresh";
    private const string CaminhoCookie = "/api/auth";

    [HttpPost("entrar")]
    [AllowAnonymous]
    public async Task<SessaoResponse> Entrar(EntrarRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Responder(await autenticacao.EntrarAsync(request.Email, request.Senha, ct));
    }

    [HttpPost("renovar")]
    [AllowAnonymous]
    public async Task<SessaoResponse> Renovar(CancellationToken ct)
    {
        var refresh = Request.Cookies[CookieRefresh];
        if (string.IsNullOrEmpty(refresh))
        {
            throw new NaoAutenticadoException("Sessão inválida ou expirada. Entre novamente.");
        }

        return Responder(await autenticacao.RenovarAsync(refresh, ct));
    }

    [HttpPost("sair")]
    [AllowAnonymous]
    public async Task<NoContentResult> Sair(CancellationToken ct)
    {
        await autenticacao.SairAsync(Request.Cookies[CookieRefresh], ct);
        Response.Cookies.Delete(CookieRefresh, OpcoesCookie(null));
        return NoContent();
    }

    [HttpPost("trocar-senha")]
    [Authorize(Policy = Politicas.PermiteSenhaProvisoria)]
    public async Task<SessaoResponse> TrocarSenha(TrocarSenhaRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Responder(await autenticacao.TrocarSenhaAsync(User.IdUsuario(), request.SenhaAtual, request.NovaSenha, ct));
    }

    [HttpGet("eu")]
    [Authorize(Policy = Politicas.PermiteSenhaProvisoria)]
    public Task<UsuarioDto> Eu(CancellationToken ct) => autenticacao.ObterUsuarioAsync(User.IdUsuario(), ct);

    private SessaoResponse Responder(Sessao sessao)
    {
        Response.Cookies.Append(CookieRefresh, sessao.RefreshToken, OpcoesCookie(sessao.RefreshTokenExpiraEm));
        return new SessaoResponse(sessao.TokenAcesso, sessao.TokenAcessoExpiraEm, sessao.Usuario);
    }

    private static CookieOptions OpcoesCookie(DateTimeOffset? expiraEm) => new()
    {
        HttpOnly = true,                 // inacessível ao JavaScript (mitiga roubo via XSS)
        Secure = true,                   // só trafega em HTTPS
        SameSite = SameSiteMode.Strict,  // não é enviado em requisições de outros sites (mitiga CSRF)
        Path = CaminhoCookie,            // só é enviado aos endpoints de autenticação
        Expires = expiraEm,
        IsEssential = true,
    };
}
