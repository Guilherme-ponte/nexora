namespace Nexora.Domain.Common;

/// <summary>
/// Classe base de todas as entidades: identidade e igualdade por Id.
/// </summary>
public abstract class EntidadeBase
{
    public int Id { get; protected set; }

    public override bool Equals(object? obj)
    {
        if (obj is not EntidadeBase outra || outra.GetType() != GetType()) return false;
        if (Id == 0 || outra.Id == 0) return ReferenceEquals(this, outra);
        return Id == outra.Id;
    }

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}

/// <summary>
/// Violação de uma regra de negócio. A API devolve HTTP 400.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string mensagem) : base(mensagem) { }
}

/// <summary>
/// Recurso não encontrado. A API devolve HTTP 404.
/// </summary>
public class NaoEncontradoException : Exception
{
    public NaoEncontradoException(string mensagem) : base(mensagem) { }
}

/// <summary>
/// Usuário sem permissão sobre o recurso. A API devolve HTTP 403.
/// </summary>
public class AcessoNegadoException : Exception
{
    public AcessoNegadoException(string mensagem) : base(mensagem) { }
}
