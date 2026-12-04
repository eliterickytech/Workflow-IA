# tdn-business-rules-extractor

Skill para extrair recursivamente paginas e anexos do TOTVS TDN (Confluence) e converter para arquivos `.md` no padrao Markdown v2 do projeto ativo.

## Arquivos

```
tdn-business-rules-extractor/
├── SKILL.md              # documentacao principal e gatilhos
├── template.md           # template v2 com placeholders
├── agents/
│   └── openai.yaml       # display info Cowork
└── README.md             # este arquivo
```

O trabalho e feito pelo utilitario .NET `src/scripts-utils/tdn-extractor` (na solution, com testes em `tests/PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests`). Os scripts Python que ficavam aqui sairam na RIC-276.

## Uso rapido

A partir da raiz do repositorio:

```powershell
dotnet run --project src/scripts-utils/tdn-extractor -- --page-id 745751561 --output .ai/{slug}/stack/business-rules
```

Pede o cookie via prompt (input ocultado) se nao houver `TDN_COOKIE`, salva o dump na pasta temp, baixa os anexos de imagem e gera os `.md`. Imprime sumario ao final.

## Etapas isoladas

```powershell
# 1. exportar cookie de sessao
$env:TDN_COOKIE = "JSESSIONID=...; CF_Authorization=..."

# 2. so extrair e baixar, guardando o dump
dotnet run --project src/scripts-utils/tdn-extractor -- --page-id 745751561 --output .ai/{slug}/stack/business-rules --dump $env:TEMP/tdn-dump.json --skip-convert

# 3. reconverter o dump (nao precisa de cookie)
dotnet run --project src/scripts-utils/tdn-extractor -- --page-id 745751561 --output .ai/{slug}/stack/business-rules --dump $env:TEMP/tdn-dump.json --skip-extract --skip-download
```

## Como obter o cookie

1. Chrome → `https://tdn.totvs.com` ja logado.
2. F12 → Application → Cookies → `https://tdn.totvs.com`.
3. Copiar pares `nome=valor` (especialmente `JSESSIONID`, `CF_Authorization`, `cf_clearance`).
4. `$env:TDN_COOKIE = "JSESSIONID=...; CF_Authorization=..."`.

Cookie expira em algumas horas; refazer quando necessario.

## Detalhes do padrao v2

- Frontmatter inclui `Fonte URL:` e `Ultima atualizacao:` (alem dos campos do v1).
- Nomes de arquivos e pastas em kebab-case ASCII (slug do titulo TDN).
- Anexos em `assets/images/<slug-da-pagina>/<nome-seguro>.ext`, o mesmo caminho que os links de imagem usam.
- Conteudo TDN convertido fielmente no corpo do `.md`.

## Limites conhecidos

- Macros Confluence muito complexas (draw.io, fluxos avancados, embeds) viram texto na conversao — exigir revisao manual.
- Auth via cookie tem tempo de vida curto (sessao SAML SSO).
- A paginacao da REST API vai ate 5000 itens por colecao (filhos ou anexos de uma pagina).
