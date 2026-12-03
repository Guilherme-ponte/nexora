/* =====================================================================
   NEXORA LEARNING — Banco de dados corporativo (SQL Server 2019+)
   ---------------------------------------------------------------------
   Script completo usado pela API (ASP.NET Core), pelo site e pelo app
   mobile (.NET MAUI). Pode ser executado do início ao fim no SQL Server
   Management Studio, no Azure Data Studio ou com:
       sqlcmd -S localhost -U sa -P <senha> -i nexora.sql

   Conteúdo
     0. Banco de dados
     1. Tabelas (modelo físico)
     2. Índices
     3. Funções
     4. Views
     5. Procedures
     6. Triggers
     7. Dados iniciais
   ===================================================================== */

/* ---------------------------------------------------------------
   0. BANCO DE DADOS
   --------------------------------------------------------------- */
IF DB_ID(N'Nexora') IS NULL
    CREATE DATABASE Nexora COLLATE Latin1_General_100_CI_AI_SC_UTF8;
GO
USE Nexora;
GO

/* Permite rodar o script de novo: remove os objetos na ordem inversa */
DROP TABLE IF EXISTS dbo.LogAuditoria;
DROP TABLE IF EXISTS dbo.Certificados;
DROP TABLE IF EXISTS dbo.ProgressoAulas;
DROP TABLE IF EXISTS dbo.Matriculas;
DROP TABLE IF EXISTS dbo.Pagamentos;
DROP TABLE IF EXISTS dbo.Aulas;
DROP TABLE IF EXISTS dbo.Cursos;
DROP TABLE IF EXISTS dbo.Categorias;
DROP TABLE IF EXISTS dbo.Usuarios;
GO

/* ---------------------------------------------------------------
   1. TABELAS
   --------------------------------------------------------------- */

/* Usuários da plataforma. O papel define o tipo (herança na API:
   Aluno, Professor e Administrador derivam de Usuario). */
CREATE TABLE dbo.Usuarios (
    Id           INT IDENTITY(1,1) NOT NULL,
    Nome         NVARCHAR(120)     NOT NULL,
    Email        NVARCHAR(160)     NOT NULL,
    SenhaHash    NVARCHAR(200)     NOT NULL,
    Papel        NVARCHAR(20)      NOT NULL,
    Bio          NVARCHAR(500)     NULL,
    Cor          CHAR(7)           NOT NULL CONSTRAINT DF_Usuarios_Cor DEFAULT ('#6d28d9'),
    Ativo        BIT               NOT NULL CONSTRAINT DF_Usuarios_Ativo DEFAULT (1),
    CriadoEm     DATETIME2(0)      NOT NULL CONSTRAINT DF_Usuarios_CriadoEm DEFAULT (SYSUTCDATETIME()),
    AtualizadoEm DATETIME2(0)      NOT NULL CONSTRAINT DF_Usuarios_AtualizadoEm DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Usuarios PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Usuarios_Email UNIQUE (Email),
    CONSTRAINT CK_Usuarios_Papel CHECK (Papel IN (N'Aluno', N'Professor', N'Administrador')),
    CONSTRAINT CK_Usuarios_Email CHECK (Email LIKE N'%_@_%._%')
);
GO

CREATE TABLE dbo.Categorias (
    Id   INT IDENTITY(1,1) NOT NULL,
    Nome NVARCHAR(60)      NOT NULL,
    CONSTRAINT PK_Categorias PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Categorias_Nome UNIQUE (Nome)
);
GO

CREATE TABLE dbo.Cursos (
    Id             INT IDENTITY(1,1) NOT NULL,
    ProfessorId    INT               NOT NULL,
    CategoriaId    INT               NOT NULL,
    Titulo         NVARCHAR(160)     NOT NULL,
    Descricao      NVARCHAR(2000)    NOT NULL,
    Nivel          NVARCHAR(40)      NOT NULL CONSTRAINT DF_Cursos_Nivel DEFAULT (N'Iniciante'),
    Preco          DECIMAL(10,2)     NOT NULL,
    Miniatura      NVARCHAR(30)      NOT NULL CONSTRAINT DF_Cursos_Miniatura DEFAULT (N'default'),
    CargaHoraria   NVARCHAR(20)      NULL,
    Status         NVARCHAR(20)      NOT NULL CONSTRAINT DF_Cursos_Status DEFAULT (N'Rascunho'),
    AvaliacaoMedia DECIMAL(3,2)      NOT NULL CONSTRAINT DF_Cursos_Avaliacao DEFAULT (0),
    TotalAulas     INT               NOT NULL CONSTRAINT DF_Cursos_TotalAulas DEFAULT (0),
    TotalAlunos    INT               NOT NULL CONSTRAINT DF_Cursos_TotalAlunos DEFAULT (0),
    CriadoEm       DATETIME2(0)      NOT NULL CONSTRAINT DF_Cursos_CriadoEm DEFAULT (SYSUTCDATETIME()),
    AtualizadoEm   DATETIME2(0)      NOT NULL CONSTRAINT DF_Cursos_AtualizadoEm DEFAULT (SYSUTCDATETIME()),
    Versao         ROWVERSION        NOT NULL,
    /* Contador de edições usado pela API na concorrência otimista; os triggers
       alteram a linha (e a ROWVERSION), mas não mexem neste contador. */
    VersaoEdicao   INT               NOT NULL CONSTRAINT DF_Cursos_VersaoEdicao DEFAULT (0),
    CONSTRAINT PK_Cursos PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT FK_Cursos_Professor FOREIGN KEY (ProfessorId) REFERENCES dbo.Usuarios (Id),
    CONSTRAINT FK_Cursos_Categoria FOREIGN KEY (CategoriaId) REFERENCES dbo.Categorias (Id),
    CONSTRAINT CK_Cursos_Preco CHECK (Preco >= 0),
    CONSTRAINT CK_Cursos_Status CHECK (Status IN (N'Rascunho', N'Publicado', N'Arquivado')),
    CONSTRAINT CK_Cursos_Avaliacao CHECK (AvaliacaoMedia BETWEEN 0 AND 5)
);
GO

CREATE TABLE dbo.Aulas (
    Id         INT IDENTITY(1,1) NOT NULL,
    CursoId    INT               NOT NULL,
    Titulo     NVARCHAR(160)     NOT NULL,
    Tipo       NVARCHAR(20)      NOT NULL CONSTRAINT DF_Aulas_Tipo DEFAULT (N'Video'),
    DuracaoMin INT               NOT NULL CONSTRAINT DF_Aulas_Duracao DEFAULT (0),
    Ordem      INT               NOT NULL,
    VideoUrl   NVARCHAR(400)     NULL,
    CONSTRAINT PK_Aulas PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT FK_Aulas_Curso FOREIGN KEY (CursoId) REFERENCES dbo.Cursos (Id) ON DELETE CASCADE,
    CONSTRAINT UQ_Aulas_Curso_Ordem UNIQUE (CursoId, Ordem),
    CONSTRAINT CK_Aulas_Tipo CHECK (Tipo IN (N'Video', N'Projeto', N'Quiz', N'Texto')),
    CONSTRAINT CK_Aulas_Duracao CHECK (DuracaoMin >= 0)
);
GO

CREATE TABLE dbo.Pagamentos (
    Id         INT IDENTITY(1,1) NOT NULL,
    AlunoId    INT               NOT NULL,
    CursoId    INT               NOT NULL,
    Valor      DECIMAL(10,2)     NOT NULL,
    Metodo     NVARCHAR(10)      NOT NULL,
    Status     NVARCHAR(12)      NOT NULL CONSTRAINT DF_Pagamentos_Status DEFAULT (N'Pendente'),
    GatewayId  NVARCHAR(80)      NULL,
    CriadoEm   DATETIME2(0)      NOT NULL CONSTRAINT DF_Pagamentos_CriadoEm DEFAULT (SYSUTCDATETIME()),
    AprovadoEm DATETIME2(0)      NULL,
    CONSTRAINT PK_Pagamentos PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT FK_Pagamentos_Aluno FOREIGN KEY (AlunoId) REFERENCES dbo.Usuarios (Id),
    CONSTRAINT FK_Pagamentos_Curso FOREIGN KEY (CursoId) REFERENCES dbo.Cursos (Id),
    CONSTRAINT CK_Pagamentos_Valor CHECK (Valor >= 0),
    CONSTRAINT CK_Pagamentos_Metodo CHECK (Metodo IN (N'Pix', N'Cartao', N'Boleto')),
    CONSTRAINT CK_Pagamentos_Status CHECK (Status IN (N'Pendente', N'Aprovado', N'Recusado', N'Estornado'))
);
GO

CREATE TABLE dbo.Matriculas (
    Id            INT IDENTITY(1,1) NOT NULL,
    AlunoId       INT               NOT NULL,
    CursoId       INT               NOT NULL,
    PagamentoId   INT               NULL,
    Progresso     TINYINT           NOT NULL CONSTRAINT DF_Matriculas_Progresso DEFAULT (0),
    MatriculadoEm DATETIME2(0)      NOT NULL CONSTRAINT DF_Matriculas_Data DEFAULT (SYSUTCDATETIME()),
    ConcluidoEm   DATETIME2(0)      NULL,
    AtualizadoEm  DATETIME2(0)      NOT NULL CONSTRAINT DF_Matriculas_AtualizadoEm DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Matriculas PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Matriculas_Aluno_Curso UNIQUE (AlunoId, CursoId),
    CONSTRAINT FK_Matriculas_Aluno FOREIGN KEY (AlunoId) REFERENCES dbo.Usuarios (Id),
    CONSTRAINT FK_Matriculas_Curso FOREIGN KEY (CursoId) REFERENCES dbo.Cursos (Id) ON DELETE CASCADE,
    CONSTRAINT FK_Matriculas_Pagamento FOREIGN KEY (PagamentoId) REFERENCES dbo.Pagamentos (Id),
    CONSTRAINT CK_Matriculas_Progresso CHECK (Progresso BETWEEN 0 AND 100)
);
GO

CREATE TABLE dbo.ProgressoAulas (
    MatriculaId INT          NOT NULL,
    AulaId      INT          NOT NULL,
    ConcluidaEm DATETIME2(0) NOT NULL CONSTRAINT DF_ProgressoAulas_Data DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_ProgressoAulas PRIMARY KEY CLUSTERED (MatriculaId, AulaId),
    CONSTRAINT FK_ProgressoAulas_Matricula FOREIGN KEY (MatriculaId) REFERENCES dbo.Matriculas (Id) ON DELETE CASCADE,
    CONSTRAINT FK_ProgressoAulas_Aula FOREIGN KEY (AulaId) REFERENCES dbo.Aulas (Id)
);
GO

CREATE TABLE dbo.Certificados (
    Id          INT IDENTITY(1,1) NOT NULL,
    MatriculaId INT               NOT NULL,
    Codigo      CHAR(12)          NOT NULL,
    EmitidoEm   DATETIME2(0)      NOT NULL CONSTRAINT DF_Certificados_Data DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Certificados PRIMARY KEY CLUSTERED (Id),
    CONSTRAINT UQ_Certificados_Matricula UNIQUE (MatriculaId),
    CONSTRAINT UQ_Certificados_Codigo UNIQUE (Codigo),
    CONSTRAINT FK_Certificados_Matricula FOREIGN KEY (MatriculaId) REFERENCES dbo.Matriculas (Id) ON DELETE CASCADE
);
GO

/* Trilha de auditoria preenchida pelos triggers (LGPD e segurança). */
CREATE TABLE dbo.LogAuditoria (
    Id         BIGINT IDENTITY(1,1) NOT NULL,
    Tabela     SYSNAME              NOT NULL,
    RegistroId INT                  NOT NULL,
    Acao       NVARCHAR(10)         NOT NULL,
    Detalhes   NVARCHAR(1000)       NULL,
    UsuarioId  INT                  NULL,
    UsuarioBd  SYSNAME              NOT NULL CONSTRAINT DF_Log_UsuarioBd DEFAULT (SUSER_SNAME()),
    Data       DATETIME2(0)         NOT NULL CONSTRAINT DF_Log_Data DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_LogAuditoria PRIMARY KEY CLUSTERED (Id)
);
GO

/* ---------------------------------------------------------------
   2. ÍNDICES (consultas mais frequentes da API)
   --------------------------------------------------------------- */
CREATE NONCLUSTERED INDEX IX_Cursos_Status_Categoria ON dbo.Cursos (Status, CategoriaId) INCLUDE (Titulo, Preco, AvaliacaoMedia, TotalAlunos);
CREATE NONCLUSTERED INDEX IX_Cursos_Professor        ON dbo.Cursos (ProfessorId);
CREATE NONCLUSTERED INDEX IX_Cursos_AtualizadoEm     ON dbo.Cursos (AtualizadoEm);
CREATE NONCLUSTERED INDEX IX_Matriculas_Curso        ON dbo.Matriculas (CursoId) INCLUDE (AlunoId, Progresso);
CREATE NONCLUSTERED INDEX IX_Matriculas_Aluno_Atualizacao ON dbo.Matriculas (AlunoId, AtualizadoEm);
CREATE NONCLUSTERED INDEX IX_Pagamentos_Curso_Status ON dbo.Pagamentos (CursoId, Status) INCLUDE (Valor, AprovadoEm);
CREATE NONCLUSTERED INDEX IX_Pagamentos_Aluno        ON dbo.Pagamentos (AlunoId);
CREATE NONCLUSTERED INDEX IX_ProgressoAulas_Aula     ON dbo.ProgressoAulas (AulaId);
CREATE NONCLUSTERED INDEX IX_LogAuditoria_Tabela     ON dbo.LogAuditoria (Tabela, RegistroId);
GO

/* ---------------------------------------------------------------
   3. FUNÇÕES
   --------------------------------------------------------------- */

/* Percentual de aulas concluídas de uma matrícula (0 a 100). */
CREATE OR ALTER FUNCTION dbo.fn_ProgressoMatricula (@MatriculaId INT)
RETURNS TINYINT
AS
BEGIN
    DECLARE @Total INT, @Feitas INT;

    SELECT @Total = COUNT(*)
    FROM dbo.Aulas a
    JOIN dbo.Matriculas m ON m.CursoId = a.CursoId
    WHERE m.Id = @MatriculaId;

    SELECT @Feitas = COUNT(*)
    FROM dbo.ProgressoAulas p
    WHERE p.MatriculaId = @MatriculaId;

    IF @Total = 0 RETURN 0;
    /* Correção: 100% só quando todas as aulas foram concluídas; antes,
       199 de 200 aulas arredondava para 100 e emitia o certificado (seção 9.7). */
    IF @Feitas >= @Total RETURN 100;

    DECLARE @Percentual INT = CAST(ROUND(100.0 * @Feitas / @Total, 0) AS INT);
    RETURN CAST(CASE WHEN @Percentual > 99 THEN 99 ELSE @Percentual END AS TINYINT);
END;
GO

/* Código de certificado de 12 caracteres (letras e números). */
CREATE OR ALTER VIEW dbo.vw_NovoCodigo
AS
SELECT UPPER(LEFT(REPLACE(CONVERT(CHAR(36), NEWID()), '-', ''), 12)) AS Codigo;
GO

/* ---------------------------------------------------------------
   4. VIEWS
   --------------------------------------------------------------- */

/* Catálogo público: só cursos publicados, com professor e categoria. */
CREATE OR ALTER VIEW dbo.vw_CursosCatalogo
AS
SELECT c.Id,
       c.Titulo,
       c.Descricao,
       c.Nivel,
       c.Preco,
       c.Miniatura,
       c.CargaHoraria,
       c.AvaliacaoMedia,
       c.TotalAulas,
       c.TotalAlunos,
       c.ProfessorId,
       u.Nome  AS ProfessorNome,
       c.CategoriaId,
       cat.Nome AS Categoria,
       c.AtualizadoEm
FROM dbo.Cursos c
JOIN dbo.Usuarios   u   ON u.Id = c.ProfessorId
JOIN dbo.Categorias cat ON cat.Id = c.CategoriaId
WHERE c.Status = N'Publicado';
GO

/* Receita bruta por curso (somente pagamentos aprovados). */
CREATE OR ALTER VIEW dbo.vw_ReceitaPorCurso
AS
SELECT c.Id AS CursoId,
       c.ProfessorId,
       c.Titulo,
       COUNT(p.Id)               AS Vendas,
       ISNULL(SUM(p.Valor), 0)   AS ReceitaBruta
FROM dbo.Cursos c
LEFT JOIN dbo.Pagamentos p ON p.CursoId = c.Id AND p.Status = N'Aprovado'
GROUP BY c.Id, c.ProfessorId, c.Titulo;
GO

/* ---------------------------------------------------------------
   5. PROCEDURES
   Erros de regra de negócio usam THROW 5xxxx; a API converte
   esses números em respostas HTTP 400, 404 ou 409.
   --------------------------------------------------------------- */

/* Catálogo com busca, filtro e paginação. */
CREATE OR ALTER PROCEDURE dbo.sp_CatalogoCursos
    @Busca          NVARCHAR(100) = NULL,
    @Categoria      NVARCHAR(60)  = NULL,
    @Pagina         INT           = 1,
    @TamanhoPagina  INT           = 20
AS
BEGIN
    SET NOCOUNT ON;
    IF @Pagina < 1 SET @Pagina = 1;
    IF @TamanhoPagina NOT BETWEEN 1 AND 100 SET @TamanhoPagina = 20;

    SELECT v.*, COUNT(*) OVER () AS TotalRegistros
    FROM dbo.vw_CursosCatalogo v
    WHERE (@Busca IS NULL OR v.Titulo LIKE N'%' + @Busca + N'%' OR v.Descricao LIKE N'%' + @Busca + N'%')
      AND (@Categoria IS NULL OR v.Categoria = @Categoria)
    ORDER BY v.TotalAlunos DESC, v.Id
    OFFSET (@Pagina - 1) * @TamanhoPagina ROWS
    FETCH NEXT @TamanhoPagina ROWS ONLY;
END;
GO

/* Compra e matrícula em uma única transação.
   Registra o pagamento aprovado; o trigger trg_Pagamentos_GerarMatricula
   cria a matrícula. Em produção, o status vem do webhook do gateway. */
CREATE OR ALTER PROCEDURE dbo.sp_MatricularAluno
    @AlunoId     INT,
    @CursoId     INT,
    @Metodo      NVARCHAR(10) = N'Pix',
    @GatewayId   NVARCHAR(80) = NULL,
    @MatriculaId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Usuarios WHERE Id = @AlunoId AND Papel = N'Aluno' AND Ativo = 1)
        THROW 50001, N'Aluno não encontrado ou inativo.', 1;

    DECLARE @Preco DECIMAL(10,2);
    SELECT @Preco = Preco FROM dbo.Cursos WHERE Id = @CursoId AND Status = N'Publicado';
    IF @Preco IS NULL
        THROW 50002, N'Curso não encontrado ou não publicado.', 1;

    BEGIN TRANSACTION;
        /* Correção: a verificação de duplicidade fica dentro da transação, com
           UPDLOCK e HOLDLOCK, para impedir duas compras simultâneas (seção 9.7). */
        IF EXISTS (SELECT 1 FROM dbo.Matriculas WITH (UPDLOCK, HOLDLOCK)
                   WHERE AlunoId = @AlunoId AND CursoId = @CursoId)
            THROW 50003, N'O aluno já está matriculado neste curso.', 1;

        INSERT INTO dbo.Pagamentos (AlunoId, CursoId, Valor, Metodo, Status, GatewayId, AprovadoEm)
        VALUES (@AlunoId, @CursoId, @Preco, @Metodo, N'Aprovado', ISNULL(@GatewayId, CONCAT(N'SIM-', NEWID())), SYSUTCDATETIME());

        SELECT @MatriculaId = Id FROM dbo.Matriculas WHERE AlunoId = @AlunoId AND CursoId = @CursoId;
    COMMIT TRANSACTION;

    SELECT m.Id, m.AlunoId, m.CursoId, m.Progresso, m.MatriculadoEm
    FROM dbo.Matriculas m WHERE m.Id = @MatriculaId;
END;
GO

/* Marca uma aula como concluída. O trigger recalcula o progresso
   e emite o certificado quando o aluno chega a 100%. */
CREATE OR ALTER PROCEDURE dbo.sp_ConcluirAula
    @AlunoId     INT,
    @AulaId      INT,
    @ConcluidaEm DATETIME2(0) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @CursoId INT, @MatriculaId INT;
    SELECT @CursoId = CursoId FROM dbo.Aulas WHERE Id = @AulaId;
    IF @CursoId IS NULL
        THROW 50004, N'Aula não encontrada.', 1;

    SELECT @MatriculaId = Id FROM dbo.Matriculas WHERE AlunoId = @AlunoId AND CursoId = @CursoId;
    IF @MatriculaId IS NULL
        THROW 50005, N'O aluno não está matriculado no curso desta aula.', 1;

    /* Correção: duas conclusões simultâneas da mesma aula (por exemplo, o app
       sincronizando enquanto o site envia) podiam passar juntas pelo IF e a
       segunda batia na chave primária (erro 500). Agora a repetição é aceita
       sem erro: a operação é idempotente. */
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM dbo.ProgressoAulas WHERE MatriculaId = @MatriculaId AND AulaId = @AulaId)
            INSERT INTO dbo.ProgressoAulas (MatriculaId, AulaId, ConcluidaEm)
            VALUES (@MatriculaId, @AulaId, ISNULL(@ConcluidaEm, SYSUTCDATETIME()));
    END TRY
    BEGIN CATCH
        IF ERROR_NUMBER() NOT IN (2627, 2601) THROW;   -- 2627/2601: chave duplicada
    END CATCH;

    SELECT m.Id AS MatriculaId,
           m.CursoId,
           m.Progresso,
           CAST(CASE WHEN m.ConcluidoEm IS NULL THEN 0 ELSE 1 END AS BIT) AS Concluido,
           c.Codigo AS CertificadoCodigo
    FROM dbo.Matriculas m
    LEFT JOIN dbo.Certificados c ON c.MatriculaId = m.Id
    WHERE m.Id = @MatriculaId;
END;
GO

/* Emite (ou devolve) o certificado de uma matrícula concluída. */
CREATE OR ALTER PROCEDURE dbo.sp_EmitirCertificado
    @MatriculaId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Matriculas WHERE Id = @MatriculaId AND Progresso = 100)
        THROW 50006, N'O curso ainda não foi concluído.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Certificados WHERE MatriculaId = @MatriculaId)
        INSERT INTO dbo.Certificados (MatriculaId, Codigo)
        SELECT @MatriculaId, Codigo FROM dbo.vw_NovoCodigo;

    SELECT c.Codigo, c.EmitidoEm, u.Nome AS Aluno, cu.Titulo AS Curso, cu.CargaHoraria
    FROM dbo.Certificados c
    JOIN dbo.Matriculas m ON m.Id = c.MatriculaId
    JOIN dbo.Usuarios u   ON u.Id = m.AlunoId
    JOIN dbo.Cursos cu    ON cu.Id = m.CursoId
    WHERE c.MatriculaId = @MatriculaId;
END;
GO

/* Painel do professor: uma linha por curso, com alunos, receita e repasse. */
CREATE OR ALTER PROCEDURE dbo.sp_DashboardProfessor
    @ProfessorId       INT,
    @PercentualRepasse DECIMAL(5,2) = 70.00
AS
BEGIN
    SET NOCOUNT ON;

    SELECT c.Id AS CursoId,
           c.Titulo,
           c.Status,
           c.Preco,
           c.TotalAulas,
           c.TotalAlunos,
           r.Vendas,
           r.ReceitaBruta,
           CAST(r.ReceitaBruta * @PercentualRepasse / 100 AS DECIMAL(12,2)) AS Repasse,
           CAST(ISNULL(AVG(CAST(m.Progresso AS DECIMAL(5,2))), 0) AS DECIMAL(5,2)) AS ProgressoMedio
    FROM dbo.Cursos c
    JOIN dbo.vw_ReceitaPorCurso r ON r.CursoId = c.Id
    LEFT JOIN dbo.Matriculas m    ON m.CursoId = c.Id
    WHERE c.ProfessorId = @ProfessorId
    GROUP BY c.Id, c.Titulo, c.Status, c.Preco, c.TotalAulas, c.TotalAlunos, r.Vendas, r.ReceitaBruta
    ORDER BY c.Id;
END;
GO

/* Alunos matriculados nos cursos de um professor. */
CREATE OR ALTER PROCEDURE dbo.sp_AlunosDoProfessor
    @ProfessorId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT m.Id AS MatriculaId,
           u.Id AS AlunoId,
           u.Nome,
           u.Email,
           u.Cor,
           c.Id AS CursoId,
           c.Titulo AS Curso,
           m.Progresso,
           m.MatriculadoEm
    FROM dbo.Matriculas m
    JOIN dbo.Cursos c   ON c.Id = m.CursoId
    JOIN dbo.Usuarios u ON u.Id = m.AlunoId
    WHERE c.ProfessorId = @ProfessorId
    ORDER BY m.MatriculadoEm DESC;
END;
GO

/* Relatório administrativo: vendas e receita por mês e categoria. */
CREATE OR ALTER PROCEDURE dbo.sp_RelatorioReceitaMensal
    @Ano INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT MONTH(p.AprovadoEm) AS Mes,
           cat.Nome            AS Categoria,
           COUNT(*)            AS Vendas,
           SUM(p.Valor)        AS Receita
    FROM dbo.Pagamentos p
    JOIN dbo.Cursos c       ON c.Id = p.CursoId
    JOIN dbo.Categorias cat ON cat.Id = c.CategoriaId
    WHERE p.Status = N'Aprovado'
      AND YEAR(p.AprovadoEm) = @Ano
    GROUP BY MONTH(p.AprovadoEm), cat.Nome
    ORDER BY Mes, Categoria;
END;
GO

/* ---------------------------------------------------------------
   6. TRIGGERS (todas tratam várias linhas de uma vez)
   --------------------------------------------------------------- */

/* Pagamento aprovado gera a matrícula. */
CREATE OR ALTER TRIGGER dbo.trg_Pagamentos_GerarMatricula
ON dbo.Pagamentos
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Matriculas (AlunoId, CursoId, PagamentoId, MatriculadoEm)
    SELECT i.AlunoId, i.CursoId, i.Id, ISNULL(i.AprovadoEm, SYSUTCDATETIME())
    FROM inserted i
    LEFT JOIN deleted d ON d.Id = i.Id
    WHERE i.Status = N'Aprovado'
      AND (d.Id IS NULL OR d.Status <> N'Aprovado')
      AND NOT EXISTS (SELECT 1 FROM dbo.Matriculas m WHERE m.AlunoId = i.AlunoId AND m.CursoId = i.CursoId);
END;
GO

/* Mantém Cursos.TotalAlunos sempre igual ao número de matrículas. */
CREATE OR ALTER TRIGGER dbo.trg_Matriculas_TotalAlunos
ON dbo.Matriculas
AFTER INSERT, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE c
    SET TotalAlunos  = (SELECT COUNT(*) FROM dbo.Matriculas m WHERE m.CursoId = c.Id),
        AtualizadoEm = SYSUTCDATETIME()
    FROM dbo.Cursos c
    WHERE c.Id IN (SELECT CursoId FROM inserted UNION SELECT CursoId FROM deleted);
END;
GO

/* Mantém Cursos.TotalAulas e recalcula o progresso quando o
   professor adiciona ou remove aulas. */
CREATE OR ALTER TRIGGER dbo.trg_Aulas_TotalAulas
ON dbo.Aulas
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Cursos TABLE (CursoId INT PRIMARY KEY);
    INSERT INTO @Cursos (CursoId)
    SELECT CursoId FROM inserted UNION SELECT CursoId FROM deleted;

    UPDATE c
    SET TotalAulas   = (SELECT COUNT(*) FROM dbo.Aulas a WHERE a.CursoId = c.Id),
        AtualizadoEm = SYSUTCDATETIME()
    FROM dbo.Cursos c
    JOIN @Cursos x ON x.CursoId = c.Id;

    UPDATE m
    SET Progresso    = dbo.fn_ProgressoMatricula(m.Id),
        AtualizadoEm = SYSUTCDATETIME()
    FROM dbo.Matriculas m
    JOIN @Cursos x ON x.CursoId = m.CursoId;
END;
GO

/* Aula concluída: recalcula o progresso, registra a conclusão do
   curso e emite o certificado automaticamente. */
CREATE OR ALTER TRIGGER dbo.trg_ProgressoAulas_Recalcular
ON dbo.ProgressoAulas
AFTER INSERT, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    /* A aula precisa pertencer ao curso da matrícula */
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN dbo.Matriculas m ON m.Id = i.MatriculaId
        JOIN dbo.Aulas a      ON a.Id = i.AulaId
        WHERE a.CursoId <> m.CursoId)
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 50007, N'A aula não pertence ao curso da matrícula.', 1;
    END;

    DECLARE @Matriculas TABLE (MatriculaId INT PRIMARY KEY);
    INSERT INTO @Matriculas (MatriculaId)
    SELECT MatriculaId FROM inserted UNION SELECT MatriculaId FROM deleted;

    UPDATE m
    SET Progresso    = dbo.fn_ProgressoMatricula(m.Id),
        AtualizadoEm = SYSUTCDATETIME()
    FROM dbo.Matriculas m
    JOIN @Matriculas x ON x.MatriculaId = m.Id;

    UPDATE m
    SET ConcluidoEm = CASE WHEN m.Progresso = 100 THEN ISNULL(m.ConcluidoEm, SYSUTCDATETIME()) ELSE NULL END
    FROM dbo.Matriculas m
    JOIN @Matriculas x ON x.MatriculaId = m.Id;

    INSERT INTO dbo.Certificados (MatriculaId, Codigo)
    SELECT m.Id, UPPER(LEFT(REPLACE(CONVERT(CHAR(36), NEWID()), '-', ''), 12))
    FROM dbo.Matriculas m
    JOIN @Matriculas x ON x.MatriculaId = m.Id
    WHERE m.Progresso = 100
      AND NOT EXISTS (SELECT 1 FROM dbo.Certificados c WHERE c.MatriculaId = m.Id);
END;
GO

/* Auditoria de cursos: criação, exclusão e mudança de preço ou status. */
CREATE OR ALTER TRIGGER dbo.trg_Cursos_Auditoria
ON dbo.Cursos
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @UsuarioId INT = TRY_CAST(SESSION_CONTEXT(N'UsuarioId') AS INT);

    INSERT INTO dbo.LogAuditoria (Tabela, RegistroId, Acao, Detalhes, UsuarioId)
    SELECT N'Cursos', i.Id, N'INSERT', CONCAT(N'Curso criado: ', i.Titulo), @UsuarioId
    FROM inserted i
    WHERE NOT EXISTS (SELECT 1 FROM deleted);

    INSERT INTO dbo.LogAuditoria (Tabela, RegistroId, Acao, Detalhes, UsuarioId)
    SELECT N'Cursos', d.Id, N'DELETE', CONCAT(N'Curso excluído: ', d.Titulo), @UsuarioId
    FROM deleted d
    WHERE NOT EXISTS (SELECT 1 FROM inserted);

    INSERT INTO dbo.LogAuditoria (Tabela, RegistroId, Acao, Detalhes, UsuarioId)
    SELECT N'Cursos', i.Id, N'UPDATE',
           CONCAT(
               CASE WHEN i.Preco  <> d.Preco  THEN CONCAT(N'Preço: ', d.Preco, N' -> ', i.Preco, N'. ') ELSE N'' END,
               CASE WHEN i.Status <> d.Status THEN CONCAT(N'Status: ', d.Status, N' -> ', i.Status, N'.') ELSE N'' END),
           @UsuarioId
    FROM inserted i
    JOIN deleted d ON d.Id = i.Id
    WHERE i.Preco <> d.Preco OR i.Status <> d.Status;
END;
GO

/* Auditoria de usuários: mudança de papel ou bloqueio de conta. */
CREATE OR ALTER TRIGGER dbo.trg_Usuarios_Auditoria
ON dbo.Usuarios
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @UsuarioId INT = TRY_CAST(SESSION_CONTEXT(N'UsuarioId') AS INT);

    INSERT INTO dbo.LogAuditoria (Tabela, RegistroId, Acao, Detalhes, UsuarioId)
    SELECT N'Usuarios', i.Id, N'UPDATE',
           CONCAT(
               CASE WHEN i.Papel <> d.Papel THEN CONCAT(N'Papel: ', d.Papel, N' -> ', i.Papel, N'. ') ELSE N'' END,
               CASE WHEN i.Ativo <> d.Ativo THEN CASE WHEN i.Ativo = 1 THEN N'Conta reativada.' ELSE N'Conta bloqueada.' END ELSE N'' END),
           @UsuarioId
    FROM inserted i
    JOIN deleted d ON d.Id = i.Id
    WHERE i.Papel <> d.Papel OR i.Ativo <> d.Ativo;
END;
GO

/* ---------------------------------------------------------------
   7. DADOS INICIAIS (mesmos dados de demonstração do protótipo)
   Senha de todos os usuários de demonstração: 123456
   --------------------------------------------------------------- */
SET IDENTITY_INSERT dbo.Usuarios ON;
INSERT INTO dbo.Usuarios (Id, Nome, Email, SenhaHash, Papel, Bio, Cor, CriadoEm) VALUES
  (1, N'Carlos Silva', N'student@nexora.com', N'PBKDF2-SHA256$100000$h98zpMq9Iuw7skVDpqAY0A==$LvoNdig4Nhf4k89r3gaY6qnL6ml26qmf3fhSlH/osoA=', N'Aluno', N'Desenvolvedor frontend apaixonado por JavaScript.', N'#4f46e5', '2024-01-15'),
  (2, N'Ana Souza', N'ana@nexora.com', N'PBKDF2-SHA256$100000$pQbzpaA7U3Wua2WMqHiN3Q==$WvJXGY/9Ofjdfz0OdptEqdRPZcTvRdAr8X+ZSoZ5tMk=', N'Aluno', N'Estudante de Ciências da Computação.', N'#be185d', '2024-02-20'),
  (3, N'Lucas Ferreira', N'lucas@nexora.com', N'PBKDF2-SHA256$100000$MBXX2cIRmwHviiqBMDSkcQ==$4gT6SmMHcLpjS+j2fYmkuniIwE1k/3PpFv16dLBKnlU=', N'Aluno', N'UX Designer migrando para programação.', N'#c2410c', '2024-03-05'),
  (4, N'Julia Martins', N'julia@nexora.com', N'PBKDF2-SHA256$100000$KZBKwEP/oy8k6Ij0AIxS9A==$pyplI7ltzJxJdhcwkuyIqNNULvgpVLlN3+7HJhe6MPo=', N'Aluno', N'Analista de dados em transição de carreira.', N'#15803d', '2024-03-18'),
  (5, N'Thiago Rocha', N'thiago@nexora.com', N'PBKDF2-SHA256$100000$MA1JbNmODHKdvjuEhI09kA==$o0DdLc1qpdRaR2txNaScxa8M26inb+yY0pCWV202O28=', N'Aluno', N'Bacharel em Sistemas de Informação.', N'#7e22ce', '2024-04-02'),
  (6, N'Prof. Roberto Lima', N'teacher@nexora.com', N'PBKDF2-SHA256$100000$4wY59dKq1xw2W1vHLyahHw==$sD/yVPjwOsf3ab7tLFz9arokfAaZMwdaP7z116kPZBY=', N'Professor', N'15 anos de experiência em desenvolvimento web.', N'#0369a1', '2023-06-10'),
  (7, N'Prof. Mariana Costa', N'mariana@nexora.com', N'PBKDF2-SHA256$100000$bHf1qvGvPBTvnoGyDYihJA==$cLvw+rODuCY7s+Sh/OOa+PaqI3hUID5ECCGBlrywuTs=', N'Professor', N'Especialista em Data Science e Machine Learning.', N'#a21caf', '2023-08-05'),
  (8, N'Administrador Nexora', N'admin@nexora.com', N'PBKDF2-SHA256$100000$0jadEC7EmQ1g6uAYlTX0Gw==$JfH3YoqyjAoGLP0GWWNqhSPOBnw4x2hWxWndMrYFUMs=', N'Administrador', N'Conta de administração da plataforma.', N'#6d28d9', '2024-01-01');
SET IDENTITY_INSERT dbo.Usuarios OFF;
GO
SET IDENTITY_INSERT dbo.Categorias ON;
INSERT INTO dbo.Categorias (Id, Nome) VALUES
  (1, N'Programação'),
  (2, N'Data Science'),
  (3, N'Design'),
  (4, N'Back-End'),
  (5, N'Banco de Dados');
SET IDENTITY_INSERT dbo.Categorias OFF;
GO
SET IDENTITY_INSERT dbo.Cursos ON;
INSERT INTO dbo.Cursos (Id, ProfessorId, CategoriaId, Titulo, Descricao, Nivel, Preco, Miniatura, CargaHoraria, Status, AvaliacaoMedia) VALUES
  (1, 6, 1, N'JavaScript Completo — Do Zero ao Avançado', N'Domine JavaScript com projetos reais. Aprenda fundamentos, ES6+, DOM, APIs, Promises, async/await e muito mais. Ideal para iniciantes e quem quer solidificar o conhecimento.', N'Todos os níveis', 89.90, N'js', N'40h', N'Publicado', 4.80),
  (2, 6, 1, N'React do Zero ao PRO com Hooks', N'Construa aplicações modernas com React. Aprenda componentes, hooks, Context API, React Router, e integração com APIs REST. Projetos práticos do mundo real.', N'Intermediário', 119.90, N'react', N'55h', N'Publicado', 4.90),
  (3, 7, 2, N'Python para Data Science e Machine Learning', N'Aprenda Python focado em análise de dados. Pandas, NumPy, Matplotlib, Scikit-learn e muito mais. Crie modelos de ML do zero com projetos reais.', N'Iniciante ao Avançado', 139.90, N'python', N'65h', N'Publicado', 4.70),
  (4, 7, 3, N'Design UI/UX Moderno com Figma', N'Domine o Figma e crie interfaces profissionais. Aprenda design system, prototipação, pesquisa UX, testes de usabilidade e entrega para devs.', N'Todos os níveis', 79.90, N'design', N'30h', N'Publicado', 4.60),
  (5, 6, 4, N'Node.js: APIs REST com Express e MongoDB', N'Construa back-ends poderosos com Node.js. APIs RESTful, autenticação JWT, banco de dados MongoDB, deploy na nuvem e boas práticas.', N'Intermediário', 109.90, N'node', N'48h', N'Publicado', 4.80),
  (6, 7, 5, N'SQL e Banco de Dados Relacionais na Prática', N'Aprenda SQL do básico ao avançado. Modelagem, queries complexas, índices, stored procedures, transações e otimização de performance com MySQL e PostgreSQL.', N'Iniciante', 69.90, N'sql', N'35h', N'Publicado', 4.50);
SET IDENTITY_INSERT dbo.Cursos OFF;
GO
SET IDENTITY_INSERT dbo.Aulas ON;
INSERT INTO dbo.Aulas (Id, CursoId, Titulo, Tipo, DuracaoMin, Ordem) VALUES
  (1, 1, N'Introdução ao JavaScript', N'Video', 15, 1),
  (2, 1, N'Variáveis, Tipos e Operadores', N'Video', 22, 2),
  (3, 1, N'Funções e Escopo', N'Video', 28, 3),
  (4, 1, N'Arrays e Objetos', N'Video', 35, 4),
  (5, 1, N'DOM e Eventos', N'Video', 38, 5),
  (6, 1, N'Promises e Async/Await', N'Video', 42, 6),
  (7, 1, N'Projeto Final: Todo App Completo', N'Projeto', 65, 7),
  (8, 2, N'Fundamentos do React', N'Video', 20, 1),
  (9, 2, N'Componentes e Props', N'Video', 25, 2),
  (10, 2, N'useState e useEffect', N'Video', 32, 3),
  (11, 2, N'Context API e useContext', N'Video', 28, 4),
  (12, 2, N'React Router v6', N'Video', 30, 5),
  (13, 2, N'Integração com APIs REST', N'Video', 35, 6),
  (14, 2, N'Gerenciamento de Estado Avançado', N'Video', 40, 7),
  (15, 2, N'Projeto: E-commerce Completo', N'Projeto', 80, 8),
  (16, 3, N'Python Fundamentos', N'Video', 18, 1),
  (17, 3, N'NumPy para Computação Numérica', N'Video', 30, 2),
  (18, 3, N'Pandas: Manipulação de Dados', N'Video', 45, 3),
  (19, 3, N'Visualização com Matplotlib e Seaborn', N'Video', 35, 4),
  (20, 3, N'Estatística para Data Science', N'Video', 40, 5),
  (21, 3, N'Machine Learning com Scikit-learn', N'Video', 55, 6),
  (22, 3, N'Redes Neurais com TensorFlow', N'Video', 60, 7),
  (23, 3, N'NLP: Processamento de Linguagem', N'Video', 50, 8),
  (24, 3, N'Projeto: Análise de Sentimentos', N'Projeto', 90, 9),
  (25, 4, N'Introdução ao Design UI/UX', N'Video', 15, 1),
  (26, 4, N'Figma do Zero', N'Video', 25, 2),
  (27, 4, N'Design System e Componentes', N'Video', 35, 3),
  (28, 4, N'Tipografia e Cores', N'Video', 20, 4),
  (29, 4, N'Prototipação e Animações', N'Video', 30, 5),
  (30, 4, N'Projeto: App de Finanças', N'Projeto', 70, 6),
  (31, 5, N'Node.js e o Event Loop', N'Video', 20, 1),
  (32, 5, N'Express.js: Roteamento e Middleware', N'Video', 28, 2),
  (33, 5, N'MongoDB e Mongoose', N'Video', 35, 3),
  (34, 5, N'Autenticação com JWT', N'Video', 32, 4),
  (35, 5, N'Upload de Arquivos e Validação', N'Video', 25, 5),
  (36, 5, N'Testes com Jest', N'Video', 30, 6),
  (37, 5, N'Projeto: API de E-commerce', N'Projeto', 85, 7),
  (38, 6, N'Fundamentos de Banco de Dados', N'Video', 18, 1),
  (39, 6, N'DDL: Criando Estruturas', N'Video', 22, 2),
  (40, 6, N'DML: CRUD Completo', N'Video', 28, 3),
  (41, 6, N'JOINs e Subqueries', N'Video', 38, 4),
  (42, 6, N'Índices e Performance', N'Video', 32, 5),
  (43, 6, N'Projeto: Sistema de Vendas', N'Projeto', 60, 6);
SET IDENTITY_INSERT dbo.Aulas OFF;
GO
/* Pagamentos aprovados: o gatilho trg_Pagamentos_GerarMatricula cria as matrículas. */
INSERT INTO dbo.Pagamentos (AlunoId, CursoId, Valor, Metodo, Status, GatewayId, CriadoEm, AprovadoEm) VALUES
  (1, 1, 89.90, N'Pix', N'Aprovado', N'DEMO-1-1', '2024-03-01', '2024-03-01'),
  (1, 2, 119.90, N'Pix', N'Aprovado', N'DEMO-1-2', '2024-03-20', '2024-03-20'),
  (1, 5, 109.90, N'Pix', N'Aprovado', N'DEMO-1-5', '2024-04-10', '2024-04-10'),
  (2, 3, 139.90, N'Pix', N'Aprovado', N'DEMO-2-3', '2024-02-25', '2024-02-25'),
  (2, 4, 79.90, N'Pix', N'Aprovado', N'DEMO-2-4', '2024-03-10', '2024-03-10'),
  (3, 1, 89.90, N'Pix', N'Aprovado', N'DEMO-3-1', '2024-03-15', '2024-03-15'),
  (3, 6, 69.90, N'Pix', N'Aprovado', N'DEMO-3-6', '2024-04-01', '2024-04-01'),
  (4, 3, 139.90, N'Pix', N'Aprovado', N'DEMO-4-3', '2024-03-22', '2024-03-22'),
  (4, 2, 119.90, N'Pix', N'Aprovado', N'DEMO-4-2', '2024-04-05', '2024-04-05'),
  (5, 5, 109.90, N'Pix', N'Aprovado', N'DEMO-5-5', '2024-04-08', '2024-04-08'),
  (5, 6, 69.90, N'Pix', N'Aprovado', N'DEMO-5-6', '2024-04-15', '2024-04-15');
GO
/* Aulas já concluídas: o gatilho trg_ProgressoAulas_Recalcular atualiza o progresso
   e emite o certificado de quem chega a 100%. */
INSERT INTO dbo.ProgressoAulas (MatriculaId, AulaId, ConcluidaEm) VALUES
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 1), 1, '2024-03-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 1), 2, '2024-03-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 1), 3, '2024-03-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 1), 4, '2024-03-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 1), 5, '2024-03-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 2), 8, '2024-03-20'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 2), 9, '2024-03-20'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 2), 10, '2024-03-20'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 1 AND CursoId = 5), 31, '2024-04-10'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 16, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 17, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 18, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 19, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 20, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 21, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 22, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 3), 23, '2024-02-25'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 4), 25, '2024-03-10'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 4), 26, '2024-03-10'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 2 AND CursoId = 4), 27, '2024-03-10'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 1, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 2, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 3, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 4, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 5, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 6, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 1), 7, '2024-03-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 6), 38, '2024-04-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 6), 39, '2024-04-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 6), 40, '2024-04-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 3 AND CursoId = 6), 41, '2024-04-01'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 4 AND CursoId = 3), 16, '2024-03-22'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 4 AND CursoId = 3), 17, '2024-03-22'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 4 AND CursoId = 2), 8, '2024-04-05'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 5), 31, '2024-04-08'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 5), 32, '2024-04-08'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 5), 33, '2024-04-08'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 6), 38, '2024-04-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 6), 39, '2024-04-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 6), 40, '2024-04-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 6), 41, '2024-04-15'),
  ((SELECT Id FROM dbo.Matriculas WHERE AlunoId = 5 AND CursoId = 6), 42, '2024-04-15');
GO

/* ---------------------------------------------------------------
   8. USUÁRIO DA APLICAÇÃO (privilégio mínimo)
   A API conecta com este usuário, nunca com "sa". Troque a senha
   antes de usar e guarde-a em variável de ambiente / Key Vault.
   --------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'nexora_api')
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'nexora_api')
        CREATE LOGIN nexora_api WITH PASSWORD = N'Troque-Esta-Senha-123!', CHECK_POLICY = ON;
    CREATE USER nexora_api FOR LOGIN nexora_api;
END;
GO
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO nexora_api;
GRANT EXECUTE ON SCHEMA::dbo TO nexora_api;
/* Correção: a auditoria não pode ser alterada nem apagada pela API (seção 9.7). */
DENY  UPDATE, DELETE ON dbo.LogAuditoria TO nexora_api;
GO

/* ---------------------------------------------------------------
   9. CONFERÊNCIA RÁPIDA
   --------------------------------------------------------------- */
SELECT Titulo, TotalAulas, TotalAlunos FROM dbo.Cursos ORDER BY Id;
SELECT u.Nome, c.Titulo, m.Progresso, cert.Codigo
FROM dbo.Matriculas m
JOIN dbo.Usuarios u ON u.Id = m.AlunoId
JOIN dbo.Cursos c   ON c.Id = m.CursoId
LEFT JOIN dbo.Certificados cert ON cert.MatriculaId = m.Id
ORDER BY u.Nome, c.Titulo;
GO
