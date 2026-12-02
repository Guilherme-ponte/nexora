namespace Nexora.Domain.Common;

public enum PapelUsuario
{
    Aluno,
    Professor,
    Administrador
}

public enum StatusCurso
{
    Rascunho,
    Publicado,
    Arquivado
}

public enum TipoAula
{
    Video,
    Projeto,
    Quiz,
    Texto
}

public enum MetodoPagamento
{
    Pix,
    Cartao,
    Boleto
}

public enum StatusPagamento
{
    Pendente,
    Aprovado,
    Recusado,
    Estornado
}
