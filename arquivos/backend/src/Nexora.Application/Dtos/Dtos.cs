using System.ComponentModel.DataAnnotations;

namespace Nexora.Application.Dtos;

/* Objetos de transferência (entrada e saída da API).
   Records imutáveis, serializados em JSON com camelCase. */

// ---------- Autenticação e usuários ----------
public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(6)] string Senha);

public record RegistroRequest(
    [Required, MinLength(3), MaxLength(120)] string Nome,
    [Required, EmailAddress, MaxLength(160)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Senha,
    [Required, RegularExpression("^(Aluno|Professor)$")] string Papel);

public record UsuarioDto(int Id, string Nome, string Email, string Papel, string? Bio, string Cor, bool Ativo, DateTime CriadoEm);

public record AuthResponse(string Token, DateTime ExpiraEm, UsuarioDto Usuario);

public record AtualizarPerfilRequest(
    [Required, MinLength(3), MaxLength(120)] string Nome,
    [MaxLength(500)] string? Bio);

public record AlterarStatusUsuarioRequest(bool Ativo);

// ---------- Cursos ----------
public record AulaDto(int Id, int Ordem, string Titulo, string Tipo, int DuracaoMin);

public record CursoResumoDto(
    int Id, string Titulo, string Descricao, string Nivel, decimal Preco, string Miniatura,
    string? CargaHoraria, decimal AvaliacaoMedia, int TotalAulas, int TotalAlunos,
    int ProfessorId, string ProfessorNome, string Categoria);

public record CursoDetalheDto(
    int Id, string Titulo, string Descricao, string Nivel, decimal Preco, string Miniatura,
    string? CargaHoraria, string Status, decimal AvaliacaoMedia, int TotalAulas, int TotalAlunos,
    int ProfessorId, string ProfessorNome, string Categoria, DateTime AtualizadoEm,
    IReadOnlyList<AulaDto> Aulas);

public record AulaRequest(
    [Required, MaxLength(160)] string Titulo,
    [Required, RegularExpression("^(Video|Projeto|Quiz|Texto)$")] string Tipo,
    [Range(0, 600)] int DuracaoMin);

public record CursoRequest(
    [Required, MinLength(5), MaxLength(160)] string Titulo,
    [Required, MaxLength(2000)] string Descricao,
    [Required, MaxLength(60)] string Categoria,
    [MaxLength(40)] string? Nivel,
    [Range(0, 9999)] decimal Preco,
    [MaxLength(30)] string? Miniatura,
    [MaxLength(20)] string? CargaHoraria,
    [Required, MinLength(1)] IReadOnlyList<AulaRequest> Aulas,
    bool Publicar = true);

public record CategoriaDto(int Id, string Nome);

public record PaginaDto<T>(IReadOnlyList<T> Itens, int Pagina, int TamanhoPagina, int Total);

// ---------- Matrículas, progresso e certificados ----------
public record MatricularRequest(
    [Range(1, int.MaxValue)] int CursoId,
    [RegularExpression("^(Pix|Cartao|Boleto)$")] string Metodo = "Pix");

public record MatriculaDto(int Id, int AlunoId, int CursoId, byte Progresso, DateTime MatriculadoEm);

public record MatriculaDetalheDto(
    int Id, int CursoId, string Curso, string Miniatura, byte Progresso,
    DateTime MatriculadoEm, DateTime? ConcluidoEm, string? CertificadoCodigo);

// ---------- Dados pessoais (LGPD, art. 18) ----------
public record PagamentoDto(int Id, int CursoId, decimal Valor, string Metodo, string Status, DateTime CriadoEm, DateTime? AprovadoEm);

public record DadosPessoaisDto(
    UsuarioDto Usuario,
    IReadOnlyList<MatriculaDetalheDto> Matriculas,
    IReadOnlyList<PagamentoDto> Pagamentos,
    DateTime GeradoEm);

public record ConcluirAulaRequest([Range(1, int.MaxValue)] int AulaId, DateTime? ConcluidaEm = null);

public record ProgressoDto(int MatriculaId, int CursoId, byte Progresso, bool Concluido, string? CertificadoCodigo);

public record CertificadoDto(string Codigo, DateTime EmitidoEm, string Aluno, string Curso, string? CargaHoraria);

// ---------- Painéis e relatórios ----------
public record CursoDashboardDto(
    int CursoId, string Titulo, string Status, decimal Preco, int TotalAulas, int TotalAlunos,
    int Vendas, decimal ReceitaBruta, decimal Repasse, decimal ProgressoMedio);

public record DashboardProfessorDto(
    int TotalCursos, int TotalAlunos, decimal ReceitaBruta, decimal Repasse,
    IReadOnlyList<CursoDashboardDto> Cursos);

public record AlunoDoProfessorDto(
    int MatriculaId, int AlunoId, string Nome, string Email, string Cor,
    int CursoId, string Curso, byte Progresso, DateTime MatriculadoEm);

public record ReceitaMensalDto(int Mes, string Categoria, int Vendas, decimal Receita);

public record LogAuditoriaDto(long Id, string Tabela, int RegistroId, string Acao, string? Detalhes, int? UsuarioId, DateTime Data);

// ---------- Sincronização (site e app mobile) ----------
public record SyncResponse(
    DateTime ServidorEm,
    IReadOnlyList<CursoDetalheDto> Cursos,
    IReadOnlyList<MatriculaDetalheDto> Matriculas,
    IReadOnlyList<AulaConcluidaDto> AulasConcluidas,
    IReadOnlyList<UsuarioDto> Professores);

public record AulaConcluidaDto(int CursoId, int AulaId);

public record SyncProgressoRequest([Required] IReadOnlyList<ConcluirAulaRequest> Itens);

public record SyncProgressoItemResultado(int AulaId, bool Sucesso, string? Erro, ProgressoDto? Progresso);
