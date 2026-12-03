"""Converte o desempenho.json do teste de carga em uma tabela Markdown (resumo do GitHub Actions)."""
import json
import sys

d = json.load(open(sys.argv[1], encoding="utf-8"))
print(f"### Teste de carga ({d['usuariosSimultaneos']} usuários simultâneos)\n")
print("| Rota | Requisições | Erros (%) | Req/s | p50 (ms) | p95 (ms) | p99 (ms) |")
print("|---|---|---|---|---|---|---|")
for r in d["resultados"]:
    print(f"| {r['rota']} | {r['requisicoes']} | {r['taxaErroPct']} | {r['porSegundo']} | "
          f"{r['p50ms']} | {r['p95ms']} | {r['p99ms']} |")
print(f"\nMetas (p95 < 1000 ms e erros < 1%) atendidas: {'sim' if d['atendeMetas'] else 'não'}")
