using Microsoft.EntityFrameworkCore;
using Nexora.Application.Abstractions;
using Nexora.Domain.Common;
using Nexora.Domain.Entities;
using Nexora.Infrastructure.Data;

namespace Nexora.Infrastructure.Repositories;

public class UsuarioRepository : IUsuarioRepository
{
    private readonly NexoraDbContext _db;
    public UsuarioRepository(NexoraDbContext db) => _db = db;

    public Task<Usuario?> ObterPorIdAsync(int id, CancellationToken ct = default)
        => _db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct = default)
        => _db.Usuarios.FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> EmailExisteAsync(string email, CancellationToken ct = default)
        => _db.Usuarios.AnyAsync(u => u.Email == email, ct);

    public Task<bool> EstaAtivoAsync(int id, CancellationToken ct = default)
        => _db.Usuarios.AsNoTracking().AnyAsync(u => u.Id == id && u.Ativo, ct);

    public async Task<IReadOnlyList<Usuario>> ListarAsync(string? busca, int pagina, int tamanho, CancellationToken ct = default)
    {
        var q = _db.Usuarios.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
            q = q.Where(u => u.Nome.Contains(busca) || u.Email.Contains(busca));
        return await q.OrderBy(u => u.Nome).Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Professor>> ListarProfessoresAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var lista = ids.ToList();
        return await _db.Usuarios.OfType<Professor>().AsNoTracking().Where(p => lista.Contains(p.Id)).ToListAsync(ct);
    }

    public void Adicionar(Usuario usuario) => _db.Usuarios.Add(usuario);
}

public class CursoRepository : ICursoRepository
{
    private readonly NexoraDbContext _db;
    public CursoRepository(NexoraDbContext db) => _db = db;

    private IQueryable<Curso> ComDetalhes() => _db.Cursos
        .Include(c => c.Aulas)
        .Include(c => c.Professor)
        .Include(c => c.Categoria);

    public Task<Curso?> ObterComAulasAsync(int id, CancellationToken ct = default)
        => ComDetalhes().FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Curso>> ListarDoProfessorAsync(int professorId, CancellationToken ct = default)
        => await ComDetalhes().AsNoTracking().Where(c => c.ProfessorId == professorId).OrderBy(c => c.Id).ToListAsync(ct);

    /// <summary>
    /// Cursos publicados, mais os do professor (inclusive rascunhos) e os
    /// que o aluno comprou (inclusive arquivados), alterados desde a data.
    /// </summary>
    public async Task<IReadOnlyList<Curso>> ListarAlteradosDesdeAsync(DateTime? desde, int? professorId,
        IEnumerable<int> cursosDoAluno, CancellationToken ct = default)
    {
        var doAluno = cursosDoAluno.ToList();
        var q = ComDetalhes().AsNoTracking().Where(c =>
            c.Status == StatusCurso.Publicado
            || (professorId != null && c.ProfessorId == professorId)
            || doAluno.Contains(c.Id));
        if (desde.HasValue)
            q = q.Where(c => c.AtualizadoEm >= desde.Value);
        return await q.OrderBy(c => c.Id).AsSplitQuery().ToListAsync(ct);
    }

    public async Task<Categoria> ObterOuCriarCategoriaAsync(string nome, CancellationToken ct = default)
    {
        var limpo = nome.Trim();
        var categoria = await _db.Categorias.FirstOrDefaultAsync(c => c.Nome == limpo, ct);
        if (categoria is not null) return categoria;
        categoria = new Categoria(limpo);
        _db.Categorias.Add(categoria);
        await _db.SaveChangesAsync(ct);
        return categoria;
    }

    public async Task<IReadOnlyList<Categoria>> ListarCategoriasAsync(CancellationToken ct = default)
        => await _db.Categorias.AsNoTracking().OrderBy(c => c.Nome).ToListAsync(ct);

    public async Task<bool> PossuiVendasOuAlunosAsync(int cursoId, CancellationToken ct = default)
        => await _db.Matriculas.AnyAsync(m => m.CursoId == cursoId, ct)
           || await _db.Pagamentos.AnyAsync(p => p.CursoId == cursoId, ct);

    public async Task RemoverProgressoDasAulasAsync(IEnumerable<int> aulaIds, CancellationToken ct = default)
    {
        var ids = aulaIds.ToList();
        await _db.ProgressoAulas.Where(p => ids.Contains(p.AulaId)).ExecuteDeleteAsync(ct);
    }

    public void Adicionar(Curso curso) => _db.Cursos.Add(curso);
    public void Remover(Curso curso) => _db.Cursos.Remove(curso);
}

public class MatriculaRepository : IMatriculaRepository
{
    private readonly NexoraDbContext _db;
    public MatriculaRepository(NexoraDbContext db) => _db = db;

    public async Task<IReadOnlyList<Matricula>> ListarDoAlunoAsync(int alunoId, DateTime? desde = null, CancellationToken ct = default)
    {
        var q = _db.Matriculas.AsNoTracking()
            .Include(m => m.Curso)
            .Include(m => m.Certificado)
            .Where(m => m.AlunoId == alunoId);
        if (desde.HasValue) q = q.Where(m => m.AtualizadoEm >= desde.Value);
        return await q.OrderByDescending(m => m.MatriculadoEm).ToListAsync(ct);
    }

    public Task<Matricula?> ObterAsync(int matriculaId, CancellationToken ct = default)
        => _db.Matriculas.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matriculaId, ct);

    public async Task<IReadOnlyList<int>> AulasConcluidasAsync(int alunoId, int cursoId, CancellationToken ct = default)
        => await (from p in _db.ProgressoAulas
                  join m in _db.Matriculas on p.MatriculaId equals m.Id
                  where m.AlunoId == alunoId && m.CursoId == cursoId
                  select p.AulaId).ToListAsync(ct);

    public async Task<IReadOnlyList<(int CursoId, int AulaId)>> TodasAulasConcluidasAsync(int alunoId, CancellationToken ct = default)
    {
        var linhas = await (from p in _db.ProgressoAulas
                            join m in _db.Matriculas on p.MatriculaId equals m.Id
                            where m.AlunoId == alunoId
                            select new { m.CursoId, p.AulaId }).ToListAsync(ct);
        return linhas.Select(l => (l.CursoId, l.AulaId)).ToList();
    }

    public async Task<IReadOnlyList<Pagamento>> ListarPagamentosAsync(int alunoId, CancellationToken ct = default)
        => await _db.Pagamentos.AsNoTracking().Where(p => p.AlunoId == alunoId).OrderBy(p => p.Id).ToListAsync(ct);
}
