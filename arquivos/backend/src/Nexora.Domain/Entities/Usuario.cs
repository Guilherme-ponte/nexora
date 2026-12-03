using Nexora.Domain.Common;

namespace Nexora.Domain.Entities;

/// <summary>
/// Usuário da plataforma. Classe abstrata: cada papel é uma subclasse
/// (herança mapeada como "tabela por hierarquia", coluna Papel).
/// </summary>
public abstract class Usuario : EntidadeBase
{
    // Cores do avatar: todas com contraste de pelo menos 4,5:1 com texto branco (WCAG 1.4.3).
    private static readonly string[] Cores =
        { "#4f46e5", "#be185d", "#c2410c", "#15803d", "#7e22ce", "#0369a1" };

    /// <summary>Paleta usada no cadastro (exposta para os testes de contraste).</summary>
    public static IReadOnlyList<string> CoresDoAvatar => Cores;

    protected Usuario() { }

    protected Usuario(string nome, string email, string senhaHash)
    {
        DefinirNome(nome);
        Email = NormalizarEmail(email);
        SenhaHash = senhaHash;
        Cor = Cores[Random.Shared.Next(Cores.Length)];
        Ativo = true;
        CriadoEm = DateTime.UtcNow;
        AtualizadoEm = CriadoEm;
    }

    public string Nome { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string SenhaHash { get; private set; } = string.Empty;
    public string? Bio { get; private set; }
    public string Cor { get; private set; } = "#6d28d9";
    public bool Ativo { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    /// <summary>Papel do usuário — cada subclasse responde o seu (polimorfismo).</summary>
    public abstract PapelUsuario Papel { get; }

    /// <summary>Professores e administradores podem criar cursos.</summary>
    public virtual bool PodeCriarCursos => false;

    public void AtualizarPerfil(string nome, string? bio)
    {
        DefinirNome(nome);
        Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
        AtualizadoEm = DateTime.UtcNow;
    }

    public void AlterarSenha(string novoHash)
    {
        SenhaHash = novoHash;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Bloquear()
    {
        Ativo = false;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Reativar()
    {
        Ativo = true;
        AtualizadoEm = DateTime.UtcNow;
    }

    /// <summary>
    /// Exclusão de conta a pedido do titular (LGPD, art. 18): remove nome, e-mail,
    /// bio e senha e bloqueia o acesso. Matrículas e pagamentos são mantidos sem
    /// identificação, por obrigação fiscal (LGPD, art. 16).
    /// </summary>
    public void Anonimizar(string hashAleatorio)
    {
        Nome = "Usuário removido";
        Email = $"removido-{Id}@nexora.invalid";
        Bio = null;
        SenhaHash = hashAleatorio;
        Ativo = false;
        AtualizadoEm = DateTime.UtcNow;
    }

    public static string NormalizarEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new DomainException("E-mail inválido.");
        return email.Trim().ToLowerInvariant();
    }

    private void DefinirNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome.Trim().Length < 3)
            throw new DomainException("O nome precisa ter ao menos 3 letras.");
        Nome = nome.Trim();
    }
}

public class Aluno : Usuario
{
    protected Aluno() { }
    public Aluno(string nome, string email, string senhaHash) : base(nome, email, senhaHash) { }

    public override PapelUsuario Papel => PapelUsuario.Aluno;

    public ICollection<Matricula> Matriculas { get; private set; } = new List<Matricula>();
}

public class Professor : Usuario
{
    protected Professor() { }
    public Professor(string nome, string email, string senhaHash) : base(nome, email, senhaHash) { }

    public override PapelUsuario Papel => PapelUsuario.Professor;
    public override bool PodeCriarCursos => true;

    public ICollection<Curso> Cursos { get; private set; } = new List<Curso>();
}

public class Administrador : Usuario
{
    protected Administrador() { }
    public Administrador(string nome, string email, string senhaHash) : base(nome, email, senhaHash) { }

    public override PapelUsuario Papel => PapelUsuario.Administrador;
    public override bool PodeCriarCursos => true;
}
