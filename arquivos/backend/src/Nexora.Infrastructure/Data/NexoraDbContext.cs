using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nexora.Application.Abstractions;
using Nexora.Domain.Common;
using Nexora.Domain.Entities;

namespace Nexora.Infrastructure.Data;

/// <summary>
/// Contexto do Entity Framework Core. O esquema é criado pelo script
/// database/nexora.sql (com procedures e triggers); aqui só fazemos o
/// mapeamento das classes para as tabelas existentes.
/// </summary>
public class NexoraDbContext : DbContext, IUnitOfWork
{
    public NexoraDbContext(DbContextOptions<NexoraDbContext> options) : base(options) { }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Curso> Cursos => Set<Curso>();
    public DbSet<Aula> Aulas => Set<Aula>();
    public DbSet<Matricula> Matriculas => Set<Matricula>();
    public DbSet<ProgressoAula> ProgressoAulas => Set<ProgressoAula>();
    public DbSet<Certificado> Certificados => Set<Certificado>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();

    public async Task SalvarAsync(int? usuarioId = null, CancellationToken ct = default)
    {
        // Informa ao SQL Server quem está alterando; os triggers de auditoria leem SESSION_CONTEXT.
        // A estratégia de repetição (EnableRetryOnFailure) exige que a transação rode dentro dela.
        var estrategia = Database.CreateExecutionStrategy();
        await estrategia.ExecuteAsync(async () =>
        {
            await using var transacao = await Database.BeginTransactionAsync(ct);
            if (usuarioId.HasValue)
                await Database.ExecuteSqlInterpolatedAsync(
                    $"EXEC sys.sp_set_session_context @key = N'UsuarioId', @value = {usuarioId.Value}", ct);
            await SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        });
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.ApplyConfiguration(new UsuarioConfig());
        mb.ApplyConfiguration(new CategoriaConfig());
        mb.ApplyConfiguration(new CursoConfig());
        mb.ApplyConfiguration(new AulaConfig());
        mb.ApplyConfiguration(new MatriculaConfig());
        mb.ApplyConfiguration(new ProgressoAulaConfig());
        mb.ApplyConfiguration(new CertificadoConfig());
        mb.ApplyConfiguration(new PagamentoConfig());
    }
}

/* ------------------------------------------------------------------
   Mapeamentos (Fluent API). HasTrigger avisa o EF Core de que a
   tabela tem triggers, para ele não usar OUTPUT sem INTO, que o
   SQL Server não permite nesse caso.
   ------------------------------------------------------------------ */

internal class UsuarioConfig : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("Usuarios", t => t.HasTrigger("trg_Usuarios_Auditoria"));
        b.HasKey(u => u.Id);
        b.Property(u => u.Nome).HasMaxLength(120).IsRequired();
        b.Property(u => u.Email).HasMaxLength(160).IsRequired();
        b.HasIndex(u => u.Email).IsUnique();
        b.Property(u => u.SenhaHash).HasMaxLength(200).IsRequired();
        b.Property(u => u.Bio).HasMaxLength(500);
        b.Property(u => u.Cor).HasMaxLength(7).IsFixedLength().IsUnicode(false);
        b.Ignore(u => u.Papel);
        b.Ignore(u => u.PodeCriarCursos);

        // Herança: uma tabela, a coluna Papel diz qual subclasse é.
        b.HasDiscriminator<string>("Discriminador")
            .HasValue<Aluno>(nameof(PapelUsuario.Aluno))
            .HasValue<Professor>(nameof(PapelUsuario.Professor))
            .HasValue<Administrador>(nameof(PapelUsuario.Administrador));
        b.Property<string>("Discriminador").HasColumnName("Papel").HasMaxLength(20);
    }
}

internal class CategoriaConfig : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> b)
    {
        b.ToTable("Categorias");
        b.HasKey(c => c.Id);
        b.Property(c => c.Nome).HasMaxLength(60).IsRequired();
        b.HasIndex(c => c.Nome).IsUnique();
    }
}

internal class CursoConfig : IEntityTypeConfiguration<Curso>
{
    public void Configure(EntityTypeBuilder<Curso> b)
    {
        b.ToTable("Cursos", t => t.HasTrigger("trg_Cursos_Auditoria"));
        b.HasKey(c => c.Id);
        b.Property(c => c.Titulo).HasMaxLength(160).IsRequired();
        b.Property(c => c.Descricao).HasMaxLength(2000).IsRequired();
        b.Property(c => c.Nivel).HasMaxLength(40);
        b.Property(c => c.Preco).HasPrecision(10, 2);
        b.Property(c => c.Miniatura).HasMaxLength(30);
        b.Property(c => c.CargaHoraria).HasMaxLength(20);
        b.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(c => c.AvaliacaoMedia).HasPrecision(3, 2);
        // Concorrência otimista: o UPDATE só vale se ninguém salvou o curso depois que ele foi lido.
        b.Property(c => c.VersaoEdicao).IsConcurrencyToken();
        // Mantidos pelos triggers: o EF lê, mas nunca grava.
        foreach (var nome in new[] { nameof(Curso.TotalAulas), nameof(Curso.TotalAlunos) })
        {
            var prop = b.Property(nome).Metadata;
            prop.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            prop.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        }

        b.HasOne(c => c.Professor).WithMany(p => p.Cursos).HasForeignKey(c => c.ProfessorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(c => c.Categoria).WithMany().HasForeignKey(c => c.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(c => c.Aulas).WithOne().HasForeignKey(a => a.CursoId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(c => c.Aulas).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_aulas");
    }
}

internal class AulaConfig : IEntityTypeConfiguration<Aula>
{
    public void Configure(EntityTypeBuilder<Aula> b)
    {
        b.ToTable("Aulas", t => t.HasTrigger("trg_Aulas_TotalAulas"));
        b.HasKey(a => a.Id);
        b.Property(a => a.Titulo).HasMaxLength(160).IsRequired();
        b.Property(a => a.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.VideoUrl).HasMaxLength(400);
        b.HasIndex(a => new { a.CursoId, a.Ordem }).IsUnique();
    }
}

internal class MatriculaConfig : IEntityTypeConfiguration<Matricula>
{
    public void Configure(EntityTypeBuilder<Matricula> b)
    {
        b.ToTable("Matriculas", t => t.HasTrigger("trg_Matriculas_TotalAlunos"));
        b.HasKey(m => m.Id);
        b.Ignore(m => m.Concluida);
        b.HasIndex(m => new { m.AlunoId, m.CursoId }).IsUnique();
        b.HasOne(m => m.Aluno).WithMany(a => a.Matriculas).HasForeignKey(m => m.AlunoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(m => m.Curso).WithMany().HasForeignKey(m => m.CursoId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(m => m.AulasConcluidas).WithOne().HasForeignKey(p => p.MatriculaId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(m => m.Certificado).WithOne().HasForeignKey<Certificado>(c => c.MatriculaId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class ProgressoAulaConfig : IEntityTypeConfiguration<ProgressoAula>
{
    public void Configure(EntityTypeBuilder<ProgressoAula> b)
    {
        b.ToTable("ProgressoAulas", t => t.HasTrigger("trg_ProgressoAulas_Recalcular"));
        b.HasKey(p => new { p.MatriculaId, p.AulaId });
    }
}

internal class CertificadoConfig : IEntityTypeConfiguration<Certificado>
{
    public void Configure(EntityTypeBuilder<Certificado> b)
    {
        b.ToTable("Certificados");
        b.HasKey(c => c.Id);
        b.Property(c => c.Codigo).HasMaxLength(12).IsFixedLength().IsUnicode(false);
    }
}

internal class PagamentoConfig : IEntityTypeConfiguration<Pagamento>
{
    public void Configure(EntityTypeBuilder<Pagamento> b)
    {
        b.ToTable("Pagamentos", t => t.HasTrigger("trg_Pagamentos_GerarMatricula"));
        b.HasKey(p => p.Id);
        b.Property(p => p.Valor).HasPrecision(10, 2);
        b.Property(p => p.Metodo).HasConversion<string>().HasMaxLength(10);
        b.Property(p => p.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(p => p.GatewayId).HasMaxLength(80);
    }
}
