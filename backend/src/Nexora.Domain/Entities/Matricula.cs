using Nexora.Domain.Common;

namespace Nexora.Domain.Entities;

/// <summary>
/// Matrícula de um aluno em um curso. É criada pelo banco quando o
/// pagamento é aprovado (procedure sp_MatricularAluno + trigger).
/// </summary>
public class Matricula : EntidadeBase
{
    protected Matricula() { }

    public int AlunoId { get; private set; }
    public Aluno? Aluno { get; private set; }
    public int CursoId { get; private set; }
    public Curso? Curso { get; private set; }
    public int? PagamentoId { get; private set; }
    public byte Progresso { get; private set; }
    public DateTime MatriculadoEm { get; private set; }
    public DateTime? ConcluidoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    public ICollection<ProgressoAula> AulasConcluidas { get; private set; } = new List<ProgressoAula>();
    public Certificado? Certificado { get; private set; }

    public bool Concluida => Progresso == 100;

    /// <summary>
    /// Mesmo cálculo do banco (fn_ProgressoMatricula), usado pelo app
    /// mobile quando está sem internet e nos testes.
    /// </summary>
    public static byte CalcularProgresso(int aulasConcluidas, int totalAulas)
    {
        if (totalAulas <= 0) return 0;
        if (aulasConcluidas < 0 || aulasConcluidas > totalAulas)
            throw new DomainException("Número de aulas concluídas inválido.");
        // 100% só com todas as aulas concluídas (199 de 200 não pode virar 100%).
        if (aulasConcluidas == totalAulas) return 100;
        var percentual = Math.Round(100.0 * aulasConcluidas / totalAulas, MidpointRounding.AwayFromZero);
        return (byte)Math.Min(99, percentual);
    }
}

public class ProgressoAula
{
    protected ProgressoAula() { }

    public int MatriculaId { get; private set; }
    public int AulaId { get; private set; }
    public DateTime ConcluidaEm { get; private set; }
}

public class Certificado : EntidadeBase
{
    protected Certificado() { }

    public int MatriculaId { get; private set; }
    public string Codigo { get; private set; } = string.Empty;
    public DateTime EmitidoEm { get; private set; }
}

public class Pagamento : EntidadeBase
{
    protected Pagamento() { }

    public int AlunoId { get; private set; }
    public int CursoId { get; private set; }
    public decimal Valor { get; private set; }
    public MetodoPagamento Metodo { get; private set; }
    public StatusPagamento Status { get; private set; }
    public string? GatewayId { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime? AprovadoEm { get; private set; }
}
