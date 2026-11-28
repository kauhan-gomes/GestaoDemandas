using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GestaoDemandas.Infrastructure.Identidade;

/// <summary>Emite tokens de acesso (JWT HS256) e refresh tokens aleatórios.</summary>
internal sealed class EmissorTokens(IOptions<OpcoesJwt> opcoes, TimeProvider tempo)
{
    public const string ClaimSenhaProvisoria = "senha_provisoria";
    public const string ClaimFilial = "filial_id";

    private static readonly JsonWebTokenHandler Handler = new();

    public (string Token, DateTimeOffset ExpiraEm) CriarTokenAcesso(Usuario usuario)
    {
        var config = opcoes.Value;
        var agora = tempo.GetUtcNow();
        var expiraEm = agora.AddMinutes(config.MinutosTokenAcesso);

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = usuario.Id.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            ["name"] = usuario.Nome,
            ["role"] = usuario.Papel.ToString(),
        };
        if (usuario.FilialId is { } filialId)
        {
            claims[ClaimFilial] = filialId.ToString();
        }

        if (usuario.DeveTrocarSenha)
        {
            claims[ClaimSenhaProvisoria] = "true";
        }

        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = config.Emissor,
            Audience = config.Audiencia,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = expiraEm.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(config.ChaveEmBytes()), SecurityAlgorithms.HmacSha256),
        });

        return (token, expiraEm);
    }

    /// <summary>256 bits aleatórios (CSPRNG) em Base64Url.</summary>
    public static string NovoRefreshToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
