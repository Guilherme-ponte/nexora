using Nexora.Application.Abstractions;
using Nexora.Application.Dtos;
using Nexora.Domain.Common;
using Nexora.Domain.Entities;

namespace Nexora.Application.Services;

public class AuthService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IUnitOfWork _uow;
    private readonly ISenhaHasher _hasher;
    private readonly ITokenService _tokens;

    public AuthService(IUsuarioRepository usuarios, IUnitOfWork uow, ISenhaHasher hasher, ITokenService tokens)
    {
        _usuarios = usuarios;
        _uow = uow;
        _hasher = hasher;
        _tokens = tokens;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObterPorEmailAsync(Usuario.NormalizarEmail(req.Email), ct);

        // Mesma mensagem para e-mail inexistente e senha errada: não revela quais e-mails existem.
        if (usuario is null || !_hasher.Verificar(req.Senha, usuario.SenhaHash))
            throw new DomainException("E-mail ou senha incorretos.");
        if (!usuario.Ativo)
            throw new AcessoNegadoException("Esta conta está bloqueada. Fale com o suporte.");

        var (token, expira) = _tokens.Gerar(usuario);
        return new AuthResponse(token, expira, usuario.ParaDto());
    }

    public async Task<AuthResponse> RegistrarAsync(RegistroRequest req, CancellationToken ct = default)
    {
        var email = Usuario.NormalizarEmail(req.Email);
        if (await _usuarios.EmailExisteAsync(email, ct))
            throw new DomainException("Este e-mail já está cadastrado.");

        var hash = _hasher.GerarHash(req.Senha);
        Usuario usuario = req.Papel == nameof(PapelUsuario.Professor)
            ? new Professor(req.Nome, email, hash)
            : new Aluno(req.Nome, email, hash);

        _usuarios.Adicionar(usuario);
        await _uow.SalvarAsync(null, ct);

        var (token, expira) = _tokens.Gerar(usuario);
        return new AuthResponse(token, expira, usuario.ParaDto());
    }
}
