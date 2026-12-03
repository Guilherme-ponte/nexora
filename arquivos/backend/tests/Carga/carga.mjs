// Teste de carga simples da API Nexora (indicador de desempenho do Quadro 1).
// Uso: node carga.mjs http://localhost:5080 [usuarios] [requisicoes-por-rota]
// Sem dependências: usa o fetch nativo do Node.js 18 ou mais novo.

const base = (process.argv[2] ?? 'http://localhost:5080').replace(/\/$/, '');
const usuarios = Number(process.argv[3] ?? 20);       // requisições simultâneas
const porRota = Number(process.argv[4] ?? 400);       // total de requisições por rota

const rotas = ['/health', '/api/cursos', '/api/cursos/1', '/api/categorias'];

function percentil(ordenados, p) {
  if (ordenados.length === 0) return 0;
  const i = Math.min(ordenados.length - 1, Math.ceil((p / 100) * ordenados.length) - 1);
  return ordenados[Math.max(0, i)];
}

async function medirRota(rota) {
  const tempos = [];
  let erros = 0;
  let proxima = 0;
  const inicio = performance.now();

  async function usuarioVirtual() {
    while (proxima < porRota) {
      proxima++;
      const t0 = performance.now();
      try {
        const resposta = await fetch(base + rota);
        await resposta.arrayBuffer();
        if (!resposta.ok) erros++;
      } catch {
        erros++;
      }
      tempos.push(performance.now() - t0);
    }
  }

  await Promise.all(Array.from({ length: usuarios }, usuarioVirtual));
  const duracaoS = (performance.now() - inicio) / 1000;
  tempos.sort((a, b) => a - b);
  const r = (n) => Math.round(n * 10) / 10;
  return {
    rota,
    requisicoes: tempos.length,
    erros,
    taxaErroPct: r((erros / tempos.length) * 100),
    porSegundo: r(tempos.length / duracaoS),
    p50ms: r(percentil(tempos, 50)),
    p95ms: r(percentil(tempos, 95)),
    p99ms: r(percentil(tempos, 99)),
    maxms: r(tempos[tempos.length - 1]),
  };
}

// Aquecimento: a primeira chamada de cada rota compila consultas e abre conexões.
for (const rota of rotas) { try { await fetch(base + rota); } catch { /* ignora */ } }

const resultados = [];
for (const rota of rotas) resultados.push(await medirRota(rota));

const resumo = {
  data: new Date().toISOString(),
  base, usuariosSimultaneos: usuarios, requisicoesPorRota: porRota,
  metas: { p95ms: 1000, taxaErroPct: 1 },
  resultados,
  atendeMetas: resultados.every((x) => x.p95ms < 1000 && x.taxaErroPct < 1),
};
console.log(JSON.stringify(resumo, null, 2));
