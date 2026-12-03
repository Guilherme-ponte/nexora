using Nexora.Application.Dtos;
using Nexora.Domain.Entities;

namespace Nexora.Application.Services;

/// <summary>Conversões de entidades para DTOs, em um só lugar.</summary>
public static class Mapeamento
{
    public static UsuarioDto ParaDto(this Usuario u) =>
        new(u.Id, u.Nome, u.Email, u.Papel.ToString(), u.Bio, u.Cor, u.Ativo, u.CriadoEm);

    public static AulaDto ParaDto(this Aula a) =>
        new(a.Id, a.Ordem, a.Titulo, a.Tipo.ToString(), a.DuracaoMin);

    public static CursoDetalheDto ParaDetalheDto(this Curso c) =>
        new(c.Id, c.Titulo, c.Descricao, c.Nivel, c.Preco, c.Miniatura, c.CargaHoraria,
            c.Status.ToString(), c.AvaliacaoMedia, c.TotalAulas, c.TotalAlunos,
            c.ProfessorId, c.Professor?.Nome ?? "Instrutor", c.Categoria?.Nome ?? "",
            c.AtualizadoEm,
            c.Aulas.OrderBy(a => a.Ordem).Select(a => a.ParaDto()).ToList());

    public static MatriculaDetalheDto ParaDto(this Matricula m) =>
        new(m.Id, m.CursoId, m.Curso?.Titulo ?? "", m.Curso?.Miniatura ?? "default",
            m.Progresso, m.MatriculadoEm, m.ConcluidoEm, m.Certificado?.Codigo);
}
