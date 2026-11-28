using Shouldly;

namespace GestaoDemandas.Domain.Tests;

/// <summary>Teste de sanidade do esqueleto; será substituído pelos testes reais na Etapa 1.</summary>
public sealed class EsqueletoTests
{
    [Fact]
    public void AssemblyDoDominioCarrega()
    {
        typeof(AssemblyMarker).Assembly.GetName().Name.ShouldBe("GestaoDemandas.Domain");
    }
}
