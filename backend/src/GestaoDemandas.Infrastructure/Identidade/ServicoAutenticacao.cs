using GestaoDemandas.Application.Autenticacao;
using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Usuarios;
using GestaoDemandas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GestaoDemandas.Infrastructure.Identidade;

internal sealed class ServicoAutenticacao(
    UserManager<Usuario> usuarios,
    AppDbContext db,
    EmissorTokens emissor,
    IOptions<OpcoesJwt> opcoes,
    TimeProvider tempo) : IServicoAutenticacao
{
    private const string MensagemFalha = "E-mail ou senha inválidos, ou conta temporariamente bloqueada.";
    private const string MensagemSessaoInvalida = "Sessão inválida ou expirada. Entre novamente.";

    // Hash de uma senha fictícia: comparar contra ele quando o e-mail não existe iguala o tempo de resposta.
    private static readonly Lazy<string> HashFicticio = new(() =>
        new PasswordHasher<Usuario>().HashPassword(new Usuario(), Guid.NewGuid().ToString()));

    public async Task<Sessao> EntrarAsync(string email, string senha, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync(email).ConfigureAwait(false);
        if (usuario is null)
        {
            usuarios.PasswordHasher.VerifyHashedPassword(new Usuario(), HashFicticio.Value, senha);
            throw new NaoAutenticadoException(MensagemFalha);
        }

        if (!usuario.Ativo || await usuarios.IsLockedOutAsync(usuario).ConfigureAwait(false))
        {
            throw new NaoAutenticadoException(MensagemFalha);
        }

        if (!await usuarios.CheckPasswordAsync(usuario, senha).ConfigureAwait(false))
        {
            await usuarios.AccessFailedAsync(usuario).ConfigureAwait(false);
            throw new NaoAutenticadoException(MensagemFalha);
        }

        await usuarios.ResetAccessFailedCountAsync(usuario).ConfigureAwait(false);
        return await EmitirSessaoAsync(usuario, ct).ConfigureAwait(false);
    }

    public async Task<Sessao> RenovarAsync(string refreshToken, CancellationToken ct)
    {
        var agora = tempo.GetUtcNow();
        var hash = EmissorTokens.Hash(refreshToken);
        var atual = await db.RefreshTokens.SingleOrDefaultAsync(r => r.Hash == hash, ct).ConfigureAwait(false)
            ?? throw new NaoAutenticadoException(MensagemSessaoInvalida);

        if (atual.RevogadoEm is not null)
        {
            // Reuso de um token já usado/revogado: provável roubo. Encerra todas as sessões do usuário.
            await RevogarTodosAsync(atual.UsuarioId, ct).ConfigureAwait(false);
            throw new NaoAutenticadoException(MensagemSessaoInvalida);
        }

        var usuario = await usuarios.FindByIdAsync(atual.UsuarioId.ToString()).ConfigureAwait(false);
        if (atual.ExpiraEm <= agora || usuario is null || !usuario.Ativo)
        {
            throw new NaoAutenticadoException(MensagemSessaoInvalida);
        }

        try
        {
            return await EmitirSessaoAsync(usuario, ct, substituido: atual).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Duas renovações simultâneas com o mesmo token: só a primeira vale.
            throw new NaoAutenticadoException(MensagemSessaoInvalida);
        }
    }

    public async Task SairAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        var hash = EmissorTokens.Hash(refreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(r => r.Hash == hash && r.RevogadoEm == null, ct).ConfigureAwait(false);
        if (token is not null)
        {
            token.RevogadoEm = tempo.GetUtcNow();
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task<Sessao> TrocarSenhaAsync(Guid usuarioId, string senhaAtual, string novaSenha, CancellationToken ct)
    {
        var usuario = await ObterAtivoAsync(usuarioId).ConfigureAwait(false);

        if (string.Equals(senhaAtual, novaSenha, StringComparison.Ordinal))
        {
            throw new ValidacaoException(new Dictionary<string, string[]>
            {
                ["novaSenha"] = ["A nova senha deve ser diferente da atual."],
            });
        }

        (await usuarios.ChangePasswordAsync(usuario, senhaAtual, novaSenha).ConfigureAwait(false)).GarantirSucesso("novaSenha");
        usuario.DeveTrocarSenha = false;
        (await usuarios.UpdateAsync(usuario).ConfigureAwait(false)).GarantirSucesso("novaSenha");

        await RevogarTodosAsync(usuario.Id, ct).ConfigureAwait(false);
        return await EmitirSessaoAsync(usuario, ct).ConfigureAwait(false);
    }

    public async Task<UsuarioDto> ObterUsuarioAsync(Guid usuarioId, CancellationToken ct) =>
        (await ObterAtivoAsync(usuarioId).ConfigureAwait(false)).ParaDto();

    private async Task<Usuario> ObterAtivoAsync(Guid usuarioId)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString()).ConfigureAwait(false);
        return usuario is { Ativo: true } ? usuario : throw new NaoAutenticadoException(MensagemSessaoInvalida);
    }

    private async Task<Sessao> EmitirSessaoAsync(Usuario usuario, CancellationToken ct, RefreshToken? substituido = null)
    {
        var agora = tempo.GetUtcNow();
        var (tokenAcesso, expiraEm) = emissor.CriarTokenAcesso(usuario);
        var refresh = EmissorTokens.NovoRefreshToken();
        var novo = new RefreshToken
        {
            Id = Guid.CreateVersion7(agora),
            UsuarioId = usuario.Id,
            Hash = EmissorTokens.Hash(refresh),
            CriadoEm = agora,
            ExpiraEm = agora.AddDays(opcoes.Value.DiasRefreshToken),
        };
        db.RefreshTokens.Add(novo);

        if (substituido is not null)
        {
            substituido.RevogadoEm = agora;
            substituido.SubstituidoPorId = novo.Id;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new Sessao(tokenAcesso, expiraEm, refresh, novo.ExpiraEm, usuario.ParaDto());
    }

    private Task RevogarTodosAsync(Guid usuarioId, CancellationToken ct) =>
        RevogacaoSessoes.RevogarTodasAsync(db, usuarioId, tempo.GetUtcNow(), ct);
}

internal static class RevogacaoSessoes
{
    public static Task RevogarTodasAsync(AppDbContext db, Guid usuarioId, DateTimeOffset agora, CancellationToken ct) =>
        db.RefreshTokens
            .Where(r => r.UsuarioId == usuarioId && r.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevogadoEm, agora), ct);
}
