using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Filiais;

/// <summary>
/// Filial da empresa, com seu fuso horário, expediente semanal e datas sem expediente.
/// Só a gestora cria e altera filiais.
/// </summary>
public sealed class Filial
{
    public const int TamanhoMaximoNome = 80;

    private readonly List<Expediente> _expedientes = [];
    private readonly List<DataSemExpediente> _datasSemExpediente = [];

    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private Filial()
    {
        Nome = null!;
        FusoHorario = null!;
    }

    private Filial(Guid id, string nome, string fusoHorario, DateTimeOffset criadaEm)
    {
        Id = id;
        Nome = nome;
        FusoHorario = fusoHorario;
        CriadaEm = criadaEm;
        Ativa = true;
    }

    public Guid Id { get; private set; }

    public string Nome { get; private set; }

    /// <summary>Identificador IANA do fuso (ex.: America/Sao_Paulo).</summary>
    public string FusoHorario { get; private set; }

    public bool Ativa { get; private set; }

    public DateTimeOffset CriadaEm { get; private set; }

    public IReadOnlyList<Expediente> Expedientes => _expedientes;

    public IReadOnlyList<DataSemExpediente> DatasSemExpediente => _datasSemExpediente;

    public static Filial Criar(Ator autor, string nome, string fusoHorario, IEnumerable<Expediente> expedientes, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("criar filiais");

        var filial = new Filial(
            Guid.CreateVersion7(agora),
            Textos.Obrigatorio(nome, TamanhoMaximoNome, "O nome da filial"),
            ValidarFuso(fusoHorario),
            agora);
        filial.SubstituirExpediente(expedientes);
        return filial;
    }

    public void Renomear(Ator autor, string nome)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("renomear filiais");
        Nome = Textos.Obrigatorio(nome, TamanhoMaximoNome, "O nome da filial");
    }

    public void DefinirExpediente(Ator autor, IEnumerable<Expediente> expedientes)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("alterar o expediente");
        SubstituirExpediente(expedientes);
    }

    public void AdicionarDataSemExpediente(Ator autor, DateOnly data, string descricao)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("cadastrar datas sem expediente");

        if (_datasSemExpediente.Exists(d => d.Data == data))
        {
            throw new DomainException("Esta data já está cadastrada como sem expediente.");
        }

        _datasSemExpediente.Add(new DataSemExpediente(data, descricao));
    }

    public void RemoverDataSemExpediente(Ator autor, DateOnly data)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("remover datas sem expediente");

        if (_datasSemExpediente.RemoveAll(d => d.Data == data) == 0)
        {
            throw new DomainException("Data sem expediente não encontrada.");
        }
    }

    public void Desativar(Ator autor)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("desativar filiais");
        Ativa = false;
    }

    public void Ativar(Ator autor)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("ativar filiais");
        Ativa = true;
    }

    /// <summary>Calendário de trabalho da filial, usado na recorrência e no cálculo de prazos.</summary>
    public CalendarioFilial Calendario() =>
        new(TimeZoneInfo.FindSystemTimeZoneById(FusoHorario), _expedientes, _datasSemExpediente.Select(d => d.Data));

    private void SubstituirExpediente(IEnumerable<Expediente> expedientes)
    {
        ArgumentNullException.ThrowIfNull(expedientes);
        var lista = expedientes.ToList();

        // Reaproveita as regras do calendário (ao menos um dia, sem dia repetido).
        _ = new CalendarioFilial(TimeZoneInfo.Utc, lista);

        _expedientes.Clear();
        _expedientes.AddRange(lista.OrderBy(e => ((int)e.Dia + 6) % 7));
    }

    private static string ValidarFuso(string fusoHorario)
    {
        var id = fusoHorario?.Trim();
        if (string.IsNullOrEmpty(id) || !TimeZoneInfo.TryFindSystemTimeZoneById(id, out _))
        {
            throw new DomainException("Fuso horário inválido.");
        }

        return id;
    }
}
