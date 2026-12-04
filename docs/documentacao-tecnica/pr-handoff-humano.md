# Rascunho: prepara aprovacao humana dos handoffs do workflow

## Descricao da alteracao

O workflow passava a tratar pareceres tecnicos negativos e contratos incompletos
como impedimentos de execucao. Esta entrega prepara uma politica opt-in para
registrar as pendencias e solicitar decisao humana depois de cada agente.
Aprovacao avanca para a proxima etapa; ajuste retorna ao implementador.
O encerramento exige as aprovacoes humanas das tentativas atuais e preserva o
parecer tecnico, inclusive quando negativo.

Destino: `develop`. Origem: `fix/workflow-human-handoff-foundation`.
Sem ISSUE associada a esta manutencao do orquestrador.

## Processo do sistema impactado

Portal > Execucao de atividades > Handoffs, aprovacao, retomada e persistencia.

## Configuracao e migrations

- Politica interna nova: `HumanHandoffsRequired`, com valor inicial falso.
- Nenhuma variavel de ambiente adicionada ou alterada.
- Nenhuma migration nova nesta entrega; ativacao dos workflows permanece pendente.
- Projecoes dos templates atualizadas de acordo com as fontes ja versionadas.
- Entrega normal de manutencao, com destino `develop`.

## Validacao

- Dominio: 1.001 testes aprovados.
- Application: 1.407 testes aprovados.
- Agent Framework: 615 testes aprovados.
- Infraestrutura: 1.665 testes aprovados, incluindo persistencia do handoff e auditoria humana.
- Total das quatro suites: 4.688 testes aprovados, zero falhas ou testes ignorados.
- Nenhuma atividade real foi reexecutada pelo modelo.
- Fluxo completo pelo Portal ainda nao validado.

Os novos testes conferem a identidade humana, a continuacao sem repetir o agente,
o encerramento depois da ultima aprovacao, a preservacao da reprovacao tecnica e
a serializacao dos checkpoints e aprovacoes.

## Pendencias do rascunho

- [ ] Finalizar a apresentacao da decisao humana e do parecer tecnico no frontend.
- [ ] Revisar as instrucoes, guardrails e skills para a nova politica.
- [ ] Implementar PR em rascunho quando houver testes ou parecer reprovados.
- [ ] Adicionar migration de ativacao e distribuicao para os workflows.
- [ ] Validar ramificacoes paralelas e handoffs concorrentes.
- [ ] Validar ponta a ponta pelo Portal antes de disponibilizar a funcionalidade.

Escopo detalhado e limites em [entrega-handoff-humano.md](entrega-handoff-humano.md).
