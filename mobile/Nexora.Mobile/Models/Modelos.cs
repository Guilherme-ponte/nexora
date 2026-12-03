using SQLite;

namespace Nexora.Mobile.Models;

/* ---------- DTOs da API (mesmos nomes do back-end) ---------- */

public record LoginRequest(string Email, string Senha);
public record UsuarioDto(int Id, string Nome, string Email, string Papel, string? Bio, string Cor, bool Ativo, DateTime CriadoEm);
public record AuthResponse(string Token, DateTime ExpiraEm, UsuarioDto Usuario);

public record AulaDto(int Id, int Ordem, string Titulo, string Tipo, int DuracaoMin);
public record CursoDetalheDto(
    int Id, string Titulo, string Descricao, string Nivel, decimal Preco, string Miniatura,
    string? CargaHoraria, string Status, decimal AvaliacaoMedia, int TotalAulas, int TotalAlunos,
    int ProfessorId, string ProfessorNome, string Categoria, DateTime AtualizadoEm,
    List<AulaDto> Aulas);

public record MatriculaDetalheDto(
    int Id, int CursoId, string Curso, string Miniatura, byte Progresso,
    DateTime MatriculadoEm, DateTime? ConcluidoEm, string? CertificadoCodigo);

public record AulaConcluidaDto(int CursoId, int AulaId);

public record SyncResponse(
    DateTime ServidorEm,
    List<CursoDetalheDto> Cursos,
    List<MatriculaDetalheDto> Matriculas,
    List<AulaConcluidaDto> AulasConcluidas,
    List<UsuarioDto> Professores);

public record MatricularRequest(int CursoId, string Metodo);
public record MatriculaDto(int Id, int AlunoId, int CursoId, byte Progresso, DateTime MatriculadoEm);
public record ConcluirAulaRequest(int AulaId, DateTime? ConcluidaEm);
public record ProgressoDto(int MatriculaId, int CursoId, byte Progresso, bool Concluido, string? CertificadoCodigo);
public record SyncProgressoRequest(List<ConcluirAulaRequest> Itens);
public record SyncProgressoItemResultado(int AulaId, bool Sucesso, string? Erro, ProgressoDto? Progresso);

/* ---------- Tabelas do banco local (SQLite no aparelho) ---------- */

[Table("Cursos")]
public class CursoLocal
{
    [PrimaryKey] public int Id { get; set; }
    public string Titulo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string Nivel { get; set; } = "";
    public decimal Preco { get; set; }
    public string Miniatura { get; set; } = "default";
    public string Categoria { get; set; } = "";
    public string ProfessorNome { get; set; } = "";
    public string? CargaHoraria { get; set; }
    public decimal AvaliacaoMedia { get; set; }
    public int TotalAulas { get; set; }
    public int TotalAlunos { get; set; }
    public string Status { get; set; } = "Publicado";

    /// <summary>Lista de aulas guardada em JSON (o curso é lido inteiro de uma vez).</summary>
    public string AulasJson { get; set; } = "[]";

    [Ignore] public string PrecoTexto => Preco == 0 ? "Grátis" : Preco.ToString("C", Configuracao.Cultura);
    [Ignore] public string Emoji => Configuracao.EmojiDaMiniatura(Miniatura);
    [Ignore] public Color CorDaMiniatura => Configuracao.CorDaMiniatura(Miniatura);
}

[Table("Matriculas")]
public class MatriculaLocal
{
    [PrimaryKey] public int Id { get; set; }
    [Indexed] public int CursoId { get; set; }
    public string Curso { get; set; } = "";
    public string Miniatura { get; set; } = "default";
    public byte Progresso { get; set; }
    public string? CertificadoCodigo { get; set; }

    [Ignore] public double ProgressoFracao => Progresso / 100.0;
    [Ignore] public string ProgressoTexto => Progresso == 100 ? "Concluído" : $"{Progresso}% concluído";
    [Ignore] public string Emoji => Configuracao.EmojiDaMiniatura(Miniatura);
    [Ignore] public Color CorDaMiniatura => Configuracao.CorDaMiniatura(Miniatura);
}

/// <summary>
/// Aula concluída. Pendente = feita sem internet e ainda não enviada
/// para a API; o SyncService envia na próxima conexão.
/// </summary>
[Table("AulasConcluidas")]
public class AulaConcluidaLocal
{
    [PrimaryKey] public string Chave { get; set; } = "";
    [Indexed] public int CursoId { get; set; }
    public int AulaId { get; set; }
    public bool Pendente { get; set; }
    public DateTime ConcluidaEm { get; set; }

    public static string MontarChave(int cursoId, int aulaId) => $"{cursoId}_{aulaId}";
}

[Table("Meta")]
public class MetaLocal
{
    [PrimaryKey] public string Chave { get; set; } = "";
    public string Valor { get; set; } = "";
}

/* ---------- Item exibido na tela da aula ---------- */
public class AulaItem
{
    public required AulaDto Aula { get; init; }
    public bool Concluida { get; set; }
    public bool Atual { get; set; }

    public string Numero => Concluida ? "✓" : Aula.Ordem.ToString();
    public string Titulo => Aula.Titulo;
    public string Detalhe => $"{Configuracao.NomeDoTipo(Aula.Tipo)} · {Aula.DuracaoMin} min";
}
