# Testes de integração

Testam as partes juntas, contra um SQL Server real criado com `database/nexora.sql`:

| Arquivo | O que testa |
|---|---|
| `BancoTests.cs` | Procedures (`sp_MatricularAluno`, `sp_ConcluirAula`), triggers de matrícula, progresso, certificado e auditoria, e as permissões do usuário `nexora_api` |
| `ApiTests.cs` | A API inteira em memória (WebApplicationFactory) ligada ao banco: `/health`, catálogo, cadastro, compra, conclusão de aula e controle de acesso |

São 12 casos no banco e 5 na API. Cada teste cria os próprios alunos e cursos, então eles podem rodar várias vezes no mesmo banco.

## No GitHub Actions

O job **Testes de integração — banco e API** sobe um SQL Server 2022, executa o script e roda estes testes. O resultado fica no artefato `resultado-testes-integracao`.

## No seu computador

1. Suba o banco com Docker, na pasta raiz do repositório:
   ```bash
   docker compose up -d db db-init
   ```
2. Defina as variáveis de ambiente (PowerShell):
   ```powershell
   $env:NEXORA_TESTE_CONEXAO_SA = "Server=localhost,1433;Database=Nexora;User Id=sa;Password=Nexora!Local2026;TrustServerCertificate=True;Encrypt=True"
   $env:ConnectionStrings__Nexora = "Server=localhost,1433;Database=Nexora;User Id=nexora_api;Password=Troque-Esta-Senha-123!;TrustServerCertificate=True;Encrypt=True"
   $env:Jwt__Chave = "chave-local-de-teste-nexora-com-mais-de-32-caracteres"
   ```
3. Rode:
   ```bash
   dotnet test backend/tests/Nexora.IntegrationTests
   ```

Sem as variáveis, os testes falham com uma mensagem dizendo qual delas falta.
