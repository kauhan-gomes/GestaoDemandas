using System.ComponentModel.DataAnnotations;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Usuarios;
using GestaoDemandas.Domain.Comum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestaoDemandas.Api.Controllers;

public sealed record CriarUsuarioRequest(
    [Required, MaxLength(120)] string Nome,
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, EnumDataType(typeof(Papel))] Papel Papel,
    Guid? FilialId,
    [Required, MaxLength(128)] string SenhaInicial);

public sealed record AlterarUsuarioRequest(
    [Required, MaxLength(120)] string Nome,
    Guid? FilialId);

public sealed record RedefinirSenhaRequest([Required, MaxLength(128)] string NovaSenha);

[ApiController]
[Route("api/usuarios")]
[Authorize(Policy = Politicas.Gestora)]
public sealed class UsuariosController(IServicoUsuarios usuarios) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<UsuarioDto>> Listar([FromQuery] Guid? filialId, [FromQuery] bool? ativo, CancellationToken ct) =>
        usuarios.ListarAsync(filialId, ativo, ct);

    [HttpGet("carga")]
    public Task<IReadOnlyList<CargaUsuarioDto>> ListarCarga(CancellationToken ct) =>
        usuarios.ListarCargaAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<UsuarioDto> Obter(Guid id, CancellationToken ct) => usuarios.ObterAsync(id, ct);

    [HttpPost]
    public async Task<CreatedAtActionResult> Criar(CriarUsuarioRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var criado = await usuarios.CriarAsync(
            User.ParaAtor(), new NovoUsuario(request.Nome, request.Email, request.Papel, request.FilialId, request.SenhaInicial), ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpPut("{id:guid}")]
    public Task<UsuarioDto> Alterar(Guid id, AlterarUsuarioRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return usuarios.AlterarAsync(User.ParaAtor(), id, new AlteracaoUsuario(request.Nome, request.FilialId), ct);
    }

    [HttpPost("{id:guid}/desativar")]
    public async Task<NoContentResult> Desativar(Guid id, CancellationToken ct)
    {
        await usuarios.DesativarAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/ativar")]
    public async Task<NoContentResult> Ativar(Guid id, CancellationToken ct)
    {
        await usuarios.AtivarAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/redefinir-senha")]
    public async Task<NoContentResult> RedefinirSenha(Guid id, RedefinirSenhaRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        await usuarios.RedefinirSenhaAsync(User.ParaAtor(), id, request.NovaSenha, ct);
        return NoContent();
    }
}
