using Nexora.Domain.Common;

namespace Nexora.Domain.Entities;

public class Categoria : EntidadeBase
{
    protected Categoria() { }
    public Categoria(string nome) => Nome = nome.Trim();

    public string Nome { get; private set; } = string.Empty;
}

/// <summary>
/// Curso vendido na plataforma. Concentra as regras de edição,
/// publicação e organização das aulas.
/// </summary>
public class Curso : EntidadeBase
{
    private readonly List<Aula> _aulas = new();

    protected Curso() { }

    public Curso(int professorId, int categoriaId, string titulo, string descricao,
                 string nivel, decimal preco, string miniatura, string? cargaHoraria)
    {
        ProfessorId = professorId;
        CriadoEm = DateTime.UtcNow;
        Status = StatusCurso.Rascunho;
        AtualizarDados(categoriaId, titulo, descricao, nivel, preco, miniatura, cargaHoraria);
    }

    public int ProfessorId { get; private set; }
    public Professor? Professor { get; private set; }
    public int CategoriaId { get; private set; }
    public Categoria? Categoria { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string Descricao { get; private set; } = string.Empty;
    public string Nivel { get; private set; } = "Iniciante";
    public decimal Preco { get; private set; }
    public string Miniatura { get; private set; } = "default";
    public string? CargaHoraria { get; private set; }
    public StatusCurso Status { get; private set; }
    public decimal AvaliacaoMedia { get; private set; }

    /// <summary>Mantidos pelo banco (triggers trg_Aulas_TotalAulas e trg_Matriculas_TotalAlunos).</summary>
    public int TotalAulas { get; private set; }
    public int TotalAlunos { get; private set; }

    public DateTime CriadoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    /// <summary>
    /// Contador de edições, usado como token de concorrência otimista: se duas
    /// pessoas salvarem o mesmo curso ao mesmo tempo, a segunda recebe conflito
    /// (HTTP 409) em vez de apagar a alteração da primeira. A coluna ROWVERSION
    /// não serve para isso porque os triggers também alteram a linha.
    /// </summary>
    public int VersaoEdicao { get; private set; }

    public IReadOnlyCollection<Aula> Aulas => _aulas;

    public void AtualizarDados(int categoriaId, string titulo, string descricao,
                               string nivel, decimal preco, string miniatura, string? cargaHoraria)
    {
        if (string.IsNullOrWhiteSpace(titulo) || titulo.Trim().Length < 5)
            throw new DomainException("O título precisa ter ao menos 5 caracteres.");
        if (string.IsNullOrWhiteSpace(descricao))
            throw new DomainException("Informe a descrição do curso.");
        if (preco < 0 || preco > 9999)
            throw new DomainException("O preço deve ficar entre R$ 0 e R$ 9.999.");

        CategoriaId = categoriaId;
        Titulo = titulo.Trim();
        Descricao = descricao.Trim();
        Nivel = string.IsNullOrWhiteSpace(nivel) ? "Iniciante" : nivel.Trim();
        Preco = decimal.Round(preco, 2);
        Miniatura = string.IsNullOrWhiteSpace(miniatura) ? "default" : miniatura.Trim();
        CargaHoraria = cargaHoraria?.Trim();
        RegistrarEdicao();
    }

    /// <summary>
    /// Troca a lista de aulas mantendo as que já existem (pela ordem),
    /// para não apagar o progresso de quem já assistiu.
    /// </summary>
    public void DefinirAulas(IEnumerable<(string Titulo, TipoAula Tipo, int DuracaoMin)> novas)
    {
        var lista = novas.ToList();
        if (lista.Count == 0)
            throw new DomainException("O curso precisa de pelo menos uma aula.");

        for (var i = 0; i < lista.Count; i++)
        {
            var (titulo, tipo, duracao) = lista[i];
            var ordem = i + 1;
            var existente = _aulas.FirstOrDefault(a => a.Ordem == ordem);
            if (existente is null)
                _aulas.Add(new Aula(Id, titulo, tipo, duracao, ordem));
            else
                existente.Atualizar(titulo, tipo, duracao);
        }

        _aulas.RemoveAll(a => a.Ordem > lista.Count);
        RegistrarEdicao();
    }

    public void Publicar()
    {
        if (_aulas.Count == 0)
            throw new DomainException("Adicione ao menos uma aula antes de publicar.");
        Status = StatusCurso.Publicado;
        RegistrarEdicao();
    }

    public void VoltarParaRascunho()
    {
        Status = StatusCurso.Rascunho;
        RegistrarEdicao();
    }

    /// <summary>Curso com alunos não é apagado: sai do catálogo, mas os alunos mantêm o acesso.</summary>
    public void Arquivar()
    {
        Status = StatusCurso.Arquivado;
        RegistrarEdicao();
    }

    public bool PertenceA(int usuarioId) => ProfessorId == usuarioId;

    private void RegistrarEdicao()
    {
        VersaoEdicao++;
        AtualizadoEm = DateTime.UtcNow;
    }
}

public class Aula : EntidadeBase
{
    protected Aula() { }

    public Aula(int cursoId, string titulo, TipoAula tipo, int duracaoMin, int ordem)
    {
        CursoId = cursoId;
        Ordem = ordem;
        Atualizar(titulo, tipo, duracaoMin);
    }

    public int CursoId { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public TipoAula Tipo { get; private set; }
    public int DuracaoMin { get; private set; }
    public int Ordem { get; private set; }
    public string? VideoUrl { get; private set; }

    public void Atualizar(string titulo, TipoAula tipo, int duracaoMin)
    {
        if (string.IsNullOrWhiteSpace(titulo))
            throw new DomainException("Toda aula precisa de um título.");
        if (duracaoMin < 0 || duracaoMin > 600)
            throw new DomainException("A duração da aula deve ficar entre 0 e 600 minutos.");
        Titulo = titulo.Trim();
        Tipo = tipo;
        DuracaoMin = duracaoMin;
    }

    public void DefinirVideo(string? url) => VideoUrl = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
}
