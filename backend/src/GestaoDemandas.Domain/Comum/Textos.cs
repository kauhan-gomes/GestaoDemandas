namespace GestaoDemandas.Domain.Comum;

/// <summary>Normalização e validação de textos livres do domínio.</summary>
public static class Textos
{
    public const int TamanhoMinimoMotivo = 3;
    public const int TamanhoMaximoMotivo = 500;
    public const int TamanhoMinimoResolucao = 3;
    public const int TamanhoMaximoResolucao = 4000;
    public const int TamanhoMaximoComentario = 2000;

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

    internal static string Resolucao(string? valor)
    {
        var texto = Obrigatorio(valor, TamanhoMaximoResolucao, "O relato do que foi feito");
        return texto.Length < TamanhoMinimoResolucao
            ? throw new DomainException($"O relato do que foi feito deve ter ao menos {TamanhoMinimoResolucao} caracteres.")
            : texto;
    }

    internal static string Comentario(string? valor) =>
        Obrigatorio(valor, TamanhoMaximoComentario, "O comentário");

    internal static string ItemChecklist(string? valor) =>
        Obrigatorio(valor, Tickets.ItemChecklist.TamanhoMaximoTitulo, "O item do checklist");

    internal static IReadOnlyList<string> Checklist(IEnumerable<string>? itens)
    {
        if (itens is null)
        {
            return [];
        }

        var resultado = new List<string>();
        foreach (var item in itens)
        {
            if (resultado.Count >= Tickets.ItemChecklist.QuantidadeMaximaItens)
            {
                throw new DomainException($"O checklist pode ter no máximo {Tickets.ItemChecklist.QuantidadeMaximaItens} itens.");
            }

            resultado.Add(ItemChecklist(item));
        }

        return resultado;
    }
}
