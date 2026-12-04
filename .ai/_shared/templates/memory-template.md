# Template de Memoria de Projeto

Modelo canonico de UM fato duravel em `data/{slug}/memory/{nome}.md`.

Consumido pela skill `update-project-memory` e ingerido no banco pela familia de
catalog-sync `memory` (**FileToDb** — o arquivo e a fonte da verdade, excecao a
regra geral "o banco manda"). O parser le o bloco entre os `---` como pares
`chave: valor` planos: **nao aninhe alem de `metadata:`**, senao o campo e perdido
na ingestao.

## Esqueleto

```markdown
---
name: {igual_ao_nome_do_arquivo_sem_extensao}
description: "{uma linha afirmando o que este fato estabelece}"
metadata:
  node_type: memory
  type: {user|feedback|project|reference}
  originSessionId: {id-da-sessao}
---

{O fato, em 1 a 5 linhas. Afirmacao direta, sem preambulo e sem repetir o
titulo. Se houver numero, caminho, comando ou nome de campo, cite o valor exato
— e isso que torna a memoria util para outra pessoa da squad.}

**Why:** {de onde veio: decisao do operador em {data}, bug observado, limitacao
de ferramenta. Sem o porque, a proxima pessoa desfaz a regra.}

**How to apply:** {o que fazer da proxima vez, em imperativo. Termine ligando os
fatos vizinhos com [[nome_de_outra_memoria]].}
```

## Campos

| Campo | Obrigatorio | Regra |
|---|---|---|
| `name` | sim | **Identico ao nome do arquivo**, em `snake_case`. A chave no banco vem do NOME DO ARQUIVO; divergir aqui quebra dedup e rastreio. |
| `description` | sim | Uma linha, sem ponto final. E o texto que decide a relevancia na recuperacao — escreva a afirmacao, nao o assunto. |
| `metadata.node_type` | sim | Sempre `memory`. |
| `metadata.type` | sim | `user`, `feedback`, `project` ou `reference` (ver abaixo). |
| `metadata.originSessionId` | nao | Id da sessao que originou o fato, quando conhecido. |
| `metadata.modified` | nao | Timestamp ISO gravado pelo harness ao reescrever o arquivo. Nao preencher a mao. |

### Os quatro tipos

- **`user`** — quem e o operador: papel, expertise, preferencia de trabalho.
- **`feedback`** — diretriz ou correcao sobre COMO trabalhar. Exige `**Why:**` e
  `**How to apply:**`.
- **`project`** — estado, meta ou restricao do trabalho em curso que nao da para
  deduzir do codigo nem do historico git. Exige `**Why:**` e `**How to apply:**`.
  Converta data relativa em absoluta (`2026-08-01`, nunca "semana passada").
- **`reference`** — ponteiro para recurso externo (URL, dashboard, ticket).

## Regras

1. **Um fato por arquivo.** Se precisar de "e tambem", e outra memoria.
2. **Deduplicar antes de criar.** Procure em `data/{slug}/memory/` e no
   `MEMORY.md`; achando cobertura, ATUALIZE o arquivo vigente com um bloco
   `**ATUALIZACAO {AAAA-MM-DD}:**` em vez de duplicar. Fato que virou mentira se
   corrige ou se apaga — junto com a linha do indice.
3. **Indice.** Toda memoria tem UMA linha em `MEMORY.md`:
   `- [nome_do_arquivo](nome_do_arquivo.md) — gancho curto`. O indice nunca
   guarda conteudo.
4. **Links.** `[[nome_do_arquivo]]`, em `snake_case`, exatamente como o arquivo
   alvo. Alvo que ainda nao existe e valido: marca algo a escrever depois.
5. **Nunca guardar segredo.** Senha, token ou connection string com credencial
   viram o placeholder `{password}`; o valor real fica em env var. A memoria
   segue explicando o contexto. Ver [[no_passwords_in_files]].
6. **ASCII.** Markdown novo sem diacriticos (hook `ascii_markdown_guard`).
7. **Caminhos relativos.** Nunca gravar `C:\...` em arquivo (AGENTS.md 6.2).
8. **Nao gravar o obvio.** O que o repo ja registra (estrutura de codigo,
   historico git, AGENTS.md/CLAUDE.md) nao vira memoria.

## Exemplo preenchido

```markdown
---
name: dotnet_test_via_powershell_tool
description: "dotnet test so roda pela ferramenta PowerShell; na Bash o testhost falha com Acesso negado"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 155d22f2-581c-41ca-92a5-cb878004b06d
---

Rodar `dotnet test` pela ferramenta PowerShell. Pela Bash o testhost do vstest
morre com "Acesso negado" antes de executar qualquer teste. `dotnet build`
funciona nas duas.

**Why:** o testhost sobe um processo filho que a Bash deste ambiente nao
consegue anexar; o erro nao vem do projeto de teste, entao investigar o codigo
nao leva a lugar nenhum.

**How to apply:** ao rodar a suite, escolher a ferramenta PowerShell. Se o erro
aparecer, trocar a ferramenta antes de suspeitar do teste. Ver
[[orchestrator_test_suite]] e [[ric96_lessons_testhost]].
```
