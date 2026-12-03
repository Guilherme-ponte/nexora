"""Resume os arquivos coverage.cobertura.xml (coverlet) em uma tabela Markdown.
Uso: python3 cobertura.py <pasta> "<título>"  (a saída vai para o resumo do GitHub Actions)."""
import glob
import sys
import xml.etree.ElementTree as ET

pasta, titulo = sys.argv[1], sys.argv[2]
arquivos = glob.glob(f"{pasta}/**/coverage.cobertura.xml", recursive=True)
print(f"### {titulo}\n")
if not arquivos:
    print("Nenhum arquivo de cobertura encontrado.")
    sys.exit(0)
raiz = ET.parse(arquivos[0]).getroot()
print(f"**Linhas cobertas: {float(raiz.get('line-rate', 0)) * 100:.1f}%** · "
      f"ramos: {float(raiz.get('branch-rate', 0)) * 100:.1f}%\n")
print("| Projeto | Linhas | Ramos |\n|---|---|---|")
for pacote in raiz.iter("package"):
    print(f"| {pacote.get('name')} | {float(pacote.get('line-rate', 0)) * 100:.1f}% | "
          f"{float(pacote.get('branch-rate', 0)) * 100:.1f}% |")
