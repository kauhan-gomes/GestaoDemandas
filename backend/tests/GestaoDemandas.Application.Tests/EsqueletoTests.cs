using Shouldly;

namespace GestaoDemandas.Application.Tests;

/// <summary>Teste de sanidade do esqueleto; será substituído pelos testes reais nas próximas etapas.</summary>
public sealed class EsqueletoTests
{
    [Fact]
    public void AssemblyDaAplicacaoCarrega()
    {
        typeof(AssemblyMarker).Assembly.GetName().Name.ShouldBe("GestaoDemandas.Application");
    }
}
