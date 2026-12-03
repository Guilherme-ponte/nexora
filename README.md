# Nexora Learning

Escola online de tecnologia com cursos práticos, compra avulsa e acessibilidade em LIBRAS.
Projeto Integrado Multidisciplinar (PIM IV) — Análise e Desenvolvimento de Sistemas, UNIP.

## O que tem neste repositório

| Pasta | O que é | Disciplina |
|---|---|---|
| `index.html`, `css/`, `js/` | Site (web) responsivo, publicado no GitHub Pages | Desenvolvimento Web com .NET |
| `backend/` | API REST em ASP.NET Core 10, em camadas (Domain, Application, Infrastructure, Api) e testes xUnit | Desenvolvimento Web com .NET · Programação Aplicada em .NET |
| `mobile/` | App Android/iOS em .NET MAUI (MVVM, SQLite offline e sincronização) | Desenvolvimento Mobile |
| `database/nexora.sql` | Script completo do SQL Server: tabelas, índices, views, procedures, triggers e dados | Programação de Banco de Dados |
| `docker-compose.yml`, `backend/Dockerfile`, `.github/workflows/ci.yml` | Containers e pipeline CI/CD | Cloud Computing e DevOps |

## Rodar tudo com Docker (mais fácil)

```bash
docker compose up --build
```

- Site: http://localhost:8081
- API e documentação Swagger: http://localhost:8080/swagger
- Contas de demonstração (senha `123456`): `student@nexora.com` (aluno), `teacher@nexora.com` (professor), `admin@nexora.com` (administrador)

## Rodar sem Docker

1. **Banco:** abra `database/nexora.sql` no SQL Server Management Studio ou Azure Data Studio e execute (SQL Server 2019 ou mais novo).
2. **API:** precisa do .NET 10 SDK.
   ```bash
   cd backend
   dotnet test tests/Nexora.Tests   # testes unitários
   # testes de integração (precisam do banco): veja tests/Nexora.IntegrationTests/README.md
   dotnet run --project src/Nexora.Api
   ```
   Abra http://localhost:5080/swagger. A conexão com o banco fica em `src/Nexora.Api/appsettings.json`.
3. **Site:** em `js/api-config.js`, coloque `window.NEXORA_API_URL = 'http://localhost:5080';` e abra o `index.html` com o Live Server do VS Code (porta 5500). Com o endereço vazio, o site funciona sozinho em modo demonstração, como no GitHub Pages.
4. **App:** precisa do workload MAUI (`dotnet workload install maui`). No Visual Studio, escolha um emulador Android e rode o projeto `mobile/Nexora.Mobile`. No emulador, a API local fica em `http://10.0.2.2:5080` (já é o padrão do app).

## Principais rotas da API

| Método | Rota | Quem usa |
|---|---|---|
| POST | `/api/auth/login`, `/api/auth/registrar` | todos |
| GET | `/api/cursos`, `/api/cursos/{id}`, `/api/categorias` | público |
| POST/PUT/DELETE | `/api/cursos` | professor |
| POST | `/api/matriculas` | aluno |
| POST | `/api/progresso` | aluno |
| GET | `/api/sync` · POST `/api/sync/progresso` | site e app (sincronização) |
| GET/DELETE | `/api/usuarios/me/dados` · `/api/usuarios/me` | titular dos dados: baixar ou excluir os próprios dados (LGPD, art. 18) |
| GET | `/api/professor/dashboard`, `/api/professor/alunos` | professor |
| GET/PATCH | `/api/admin/usuarios`, `/api/admin/relatorios/receita`, `/api/admin/auditoria` | administrador |
| GET | `/health` | monitoramento |
