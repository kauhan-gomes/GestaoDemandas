using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Usuarios;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;
using GestaoDemandas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Identidade;

internal sealed class ServicoUsuarios(UserManager<Usuario> usuarios, AppDbContext db, TimeProvider tempo) : IServicoUsuarios
{
    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(Guid? filialId, bool? ativo, CancellationToken ct)
    {
        var consulta = db.Users.AsNoTracking();
        if (filialId is not null)
        {
            consulta = consulta.Where(u => u.FilialId == filialId);
        }

        if (ativo is not null)
        {
            consulta = consulta.Where(u => u.Ativo == ativo);
        }

        return await consulta
            .OrderBy(u => u.Nome)
            .Select(u => new UsuarioDto(u.Id, u.Nome, u.Email ?? string.Empty, u.Papel, u.FilialId, u.Ativo, u.DeveTrocarSenha))
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CargaUsuarioDto>> ListarCargaAsync(CancellationToken ct)
    {
        var agora = tempo.GetUtcNow();
        var idsAtivos = await db.Users.AsNoTracking()
            .Where(u => u.Ativo && u.Papel == Papel.Funcionario)
            .Select(u => u.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (idsAtivos.Count == 0)
        {
            return [];
        }

        var ticketsAbertos = await db.Tickets.AsNoTracking()
            .Where(t => idsAtivos.Contains(t.ResponsavelId) && t.Status != StatusTicket.Concluido && t.Status != StatusTicket.Cancelado)
            .Select(t => new
            {
                t.ResponsavelId,
                t.Status,
                t.Prazo,
                t.TempoEstimadoMinutos,
                TemPausaAberta = t.Pausas.Any(p => p.FimEm == null),
            })
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var porUsuario = ticketsAbertos.ToLookup(t => t.ResponsavelId);
        return idsAtivos
            .Select(id =>
            {
                var lista = porUsuario[id];
                var emExecucao = 0;
                var pausados = 0;
                var naFila = 0;
                var atrasados = 0;
                var estimados = 0;

                foreach (var t in lista)
                {
                    if (t.Status == StatusTicket.EmAndamento)
                    {
                        if (t.TemPausaAberta)
                        {
                            pausados++;
                        }
                        else
                        {
                            emExecucao++;
                        }
                    }
                    else
                    {
                        naFila++;
                    }

                    if (t.Prazo is { } prazo && prazo < agora)
                    {
                        atrasados++;
                    }

                    if (t.TempoEstimadoMinutos is { } min && min > 0)
                    {
                        estimados += min;
                    }
                }

                return new CargaUsuarioDto(id, emExecucao, pausados, naFila, atrasados, estimados);
            })
            .ToList();
    }

    public async Task<UsuarioDto> ObterAsync(Guid id, CancellationToken ct) =>
        (await ObterEntidadeAsync(id).ConfigureAwait(false)).ParaDto();

    public async Task<UsuarioDto> CriarAsync(Ator autor, NovoUsuario dados, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(dados);
        GarantirGestora(autor);
        await ValidarPapelEFilialAsync(dados.Papel, dados.FilialId, ct).ConfigureAwait(false);

        var email = dados.Email.Trim();
        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(tempo.GetUtcNow()),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nome = ValidarNome(dados.Nome),
            Papel = dados.Papel,
            FilialId = dados.FilialId,
            Ativo = true,
            DeveTrocarSenha = true,
            CriadoEm = tempo.GetUtcNow(),
        };

        (await usuarios.CreateAsync(usuario, dados.SenhaInicial).ConfigureAwait(false)).GarantirSucesso("senhaInicial");
        return usuario.ParaDto();
    }

    public async Task<UsuarioDto> AlterarAsync(Ator autor, Guid id, AlteracaoUsuario dados, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(dados);
        GarantirGestora(autor);
        var usuario = await ObterEntidadeAsync(id).ConfigureAwait(false);
        await ValidarPapelEFilialAsync(usuario.Papel, dados.FilialId, ct).ConfigureAwait(false);

        usuario.Nome = ValidarNome(dados.Nome);
        usuario.FilialId = dados.FilialId;
        (await usuarios.UpdateAsync(usuario).ConfigureAwait(false)).GarantirSucesso("nome");
        return usuario.ParaDto();
    }

    public async Task DesativarAsync(Ator autor, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(autor);
        GarantirGestora(autor);
        if (id == autor.Id)
        {
            throw new DomainException("Você não pode desativar o próprio usuário.");
        }

        var usuario = await ObterEntidadeAsync(id).ConfigureAwait(false);
        usuario.Ativo = false;
        (await usuarios.UpdateAsync(usuario).ConfigureAwait(false)).GarantirSucesso("ativo");
        await usuarios.UpdateSecurityStampAsync(usuario).ConfigureAwait(false);
        await RevogacaoSessoes.RevogarTodasAsync(db, usuario.Id, tempo.GetUtcNow(), ct).ConfigureAwait(false);
    }

    public async Task AtivarAsync(Ator autor, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(autor);
        GarantirGestora(autor);
        var usuario = await ObterEntidadeAsync(id).ConfigureAwait(false);
        usuario.Ativo = true;
        (await usuarios.UpdateAsync(usuario).ConfigureAwait(false)).GarantirSucesso("ativo");
    }

    public async Task RedefinirSenhaAsync(Ator autor, Guid id, string novaSenha, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(autor);
        GarantirGestora(autor);
        var usuario = await ObterEntidadeAsync(id).ConfigureAwait(false);

        // Valida a senha antes de qualquer alteração (o usuário nunca fica sem senha).
        foreach (var validador in usuarios.PasswordValidators)
        {
            (await validador.ValidateAsync(usuarios, usuario, novaSenha).ConfigureAwait(false)).GarantirSucesso("novaSenha");
        }

        usuario.PasswordHash = usuarios.PasswordHasher.HashPassword(usuario, novaSenha);
        usuario.DeveTrocarSenha = true;
        usuario.AccessFailedCount = 0;
        usuario.LockoutEnd = null;
        (await usuarios.UpdateAsync(usuario).ConfigureAwait(false)).GarantirSucesso("novaSenha");
        await usuarios.UpdateSecurityStampAsync(usuario).ConfigureAwait(false);
        await RevogacaoSessoes.RevogarTodasAsync(db, usuario.Id, tempo.GetUtcNow(), ct).ConfigureAwait(false);
    }

    private async Task<Usuario> ObterEntidadeAsync(Guid id) =>
        await usuarios.FindByIdAsync(id.ToString()).ConfigureAwait(false)
        ?? throw new NaoEncontradoException("Usuário não encontrado.");

    private async Task ValidarPapelEFilialAsync(Papel papel, Guid? filialId, CancellationToken ct)
    {
        switch (papel)
        {
            case Papel.Gestora when filialId is not null:
                throw new DomainException("A gestora não pertence a uma filial.");
            case Papel.Funcionario when filialId is null:
                throw new DomainException("Informe a filial do funcionário.");
            case Papel.Funcionario when !await db.Filiais.AnyAsync(f => f.Id == filialId && f.Ativa, ct).ConfigureAwait(false):
                throw new DomainException("Filial inexistente ou inativa.");
            case Papel.Gestora or Papel.Funcionario:
                return;
            default:
                throw new DomainException("Papel inválido.");
        }
    }

    private static string ValidarNome(string nome)
    {
        var texto = nome?.Trim();
        if (string.IsNullOrEmpty(texto) || texto.Length > Usuario.TamanhoMaximoNome)
        {
            throw new DomainException($"O nome é obrigatório e deve ter no máximo {Usuario.TamanhoMaximoNome} caracteres.");
        }

        return texto;
    }

    private static void GarantirGestora(Ator autor)
    {
        if (!autor.EhGestora)
        {
            throw new DomainException("Somente a gestora pode gerenciar usuários.");
        }
    }
}
