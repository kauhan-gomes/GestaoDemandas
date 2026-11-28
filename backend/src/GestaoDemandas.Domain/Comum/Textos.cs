namespace GestaoDemandas.Domain.Comum;

/// <summary>Normalização e validação de textos livres do domínio.</summary>
public static class Textos
{
    public const int TamanhoMinimoMotivo = 3;
    public const int TamanhoMaximoMotivo = 500;

    internal static string Obrigatorio(string? valor, int tamanhoMaximo, string campo)
    {
        var texto = valor?.Trim();
        if (string.IsNullOrEmpty(texto))
        {
            throw new DomainException($"{campo} é obrigatório.");
        }

        if (texto.Length > tamanhoMaximo)
        {
            throw new DomainException($"{campo} deve ter no máximo {tamanhoMaximo} caracteres.");
        }

        return texto;
    }

    internal static string? Opcional(string? valor, int tamanhoMaximo, string campo)
    {
        var texto = valor?.Trim();
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        return texto.Length > tamanhoMaximo
            ? throw new DomainException($"{campo} deve ter no máximo {tamanhoMaximo} caracteres.")
            : texto;
    }

    internal static string Motivo(string? valor)
    {
        var texto = Obrigatorio(valor, TamanhoMaximoMotivo, "O motivo");
        return texto.Length < TamanhoMinimoMotivo
            ? throw new DomainException($"O motivo deve ter ao menos {TamanhoMinimoMotivo} caracteres.")
            : texto;
    }
}
