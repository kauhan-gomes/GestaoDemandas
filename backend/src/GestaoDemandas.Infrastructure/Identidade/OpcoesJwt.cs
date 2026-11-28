using System.ComponentModel.DataAnnotations;

namespace GestaoDemandas.Infrastructure.Identidade;

/// <summary>Configuração do JWT (seção "Jwt"). A chave vem de user-secrets/variável de ambiente, nunca do código.</summary>
public sealed class OpcoesJwt
{
    public const string Secao = "Jwt";
    public const int TamanhoMinimoChaveBytes = 32;

    [Required]
    public string Emissor { get; set; } = string.Empty;

    [Required]
    public string Audiencia { get; set; } = string.Empty;

    /// <summary>Chave HMAC em Base64 com ao menos 32 bytes.</summary>
    [Required]
    public string ChaveAssinatura { get; set; } = string.Empty;

    [Range(1, 60)]
    public int MinutosTokenAcesso { get; set; } = 15;

    [Range(1, 30)]
    public int DiasRefreshToken { get; set; } = 7;

    internal byte[] ChaveEmBytes() => Convert.FromBase64String(ChaveAssinatura);

    internal bool ChaveValida()
    {
        try
        {
            return ChaveEmBytes().Length >= TamanhoMinimoChaveBytes;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
