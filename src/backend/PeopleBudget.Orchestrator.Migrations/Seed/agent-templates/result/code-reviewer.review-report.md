# Code Review - {ISSUE}

## Identificacao e versao revisada

- Projeto: {slug}
- ISSUE e origem dos criterios: {issue e referencia do tracker/tecnico.md aprovado}
- Data e rodada: {data/hora e numero da revisao}
- Camadas revisadas: {frontend, backend ou ambas; justificar o que nao se aplica}
- Arquivo: data/{slug}/out/{ISSUE}/code-review.md

| Repositorio | PR URL/ID | Origem -> destino | SHA origem | SHA/base do diff | Iteracao |
|-------------|-----------|-------------------|------------|------------------|----------|
| {repositorio} | {PR} | {branches} | {SHA} | {SHA/base} | {iteracao ou nao aplicavel} |

## Resumo

{Mudanca efetivamente encontrada no diff, arquivos/areas e limites da revisao.}

## Checklist dos criterios de aceite

Total: {N}. Validados: {N}. Pendentes: {N}.

Repetir um item por criterio real. Marcar [x] somente com implementacao verificada e evidencia. Manter [ ] para falha, parcial ou nao verificado. Nao aplicavel exige justificativa fora dos checks.

- [ ] {CA-ID}: {criterio completo e origem}
  - Evidencia na implementacao: {repositorio/arquivo:linha e relacao com o diff ou base confirmada}
  - Evidencia de teste: {teste/resultado comprovado, ou limitacao}
  - Situacao: {validado / parcial / nao implementado / nao verificado}

## Checklist tecnico

- [ ] Diff integral de todos os PRs inspecionado, incluindo exclusoes e renomeacoes. Evidencia: {PRs, versao e arquivos; ou pendencia}.
- [ ] Todos os criterios de aceite implementados e comprovados no checklist individual. Evidencia: {IDs; ou criterios pendentes}.
- [ ] Codigo frontend segue o padrao do sistema. Evidencia: {arquivos alterados e exemplos da mesma stack}.
- [ ] Codigo backend segue o padrao do sistema. Evidencia: {arquivos alterados e exemplos da mesma stack}.
- [ ] Ha somente codigo necessario a entrega, sem extras injustificados. Evidencia: {vinculo com criterios, callers e arquivos; ou achados}.
- [ ] Nao ficaram comentarios inline introduzidos ou alterados no diff. Evidencia: {arquivos/trechos verificados; ou ocorrencias arquivo:linha}.
- [ ] Testes e cobertura obrigatorios possuem evidencia verificavel. Evidencia: {comandos/resultados e limitacoes}.
- SonarQube (opcional): {nao utilizado, ou projeto, gate e issues consultados}. Ausencia nao bloqueia aprovacao.
- [ ] A versao atual do PR corresponde aos SHAs registrados. Evidencia: {ultima verificacao ou mudancas pendentes}.

Nao aplicavel: {justificativas; remover do checklist a camada nao impactada, sem marcar validacao ficticia}.

## Achados e tarefas de correcao

| ID | Severidade | PR / arquivo:linha | Evidencia e impacto | Correcao objetiva | Responsavel sugerido | Resolvido? |
|----|------------|--------------------|---------------------|------------------|----------------------|------------|
| {ID ou nenhum} | {CRITICAL / MEDIUM / LOW} | {local} | {fato e efeito} | {acao necessaria} | {Backend / Frontend} | {sim/nao} |

## Testes e analise estatica

{Resultados comprovados, testes somente inspecionados, cobertura, Sonar por projeto e limitacoes. Separar debito historico de problema novo.}

## Parecer final

Decisao: {APROVADO / NECESSITA AJUSTES / REPROVADO}.

{Justificativa baseada nos criterios, checks, achados e gates. Pendencia obrigatoria impede APROVADO.}

## Historico de revisoes

- {Data/rodada, SHAs, itens revalidados e mudanca do parecer.}
