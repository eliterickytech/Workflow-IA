# Aprovacao humana sem repeticao automatica do desenvolvedor

## Comportamento

- Aprovar uma etapa encerrada encaminha aos proximos agentes do grafo, na mesma
  execucao, preservando a saida e as pendencias tecnicas.
- Ajustar retorna ao implementador com o comentario humano, na mesma execucao.
- Rejeitar encerra conforme a decisao humana.
- Aprovar o inicio, antes de qualquer agente executar, continua iniciando a primeira etapa.
- Uma aprovacao ja decidida e recusada antes de reenfileirar trabalho.
- Uma etapa encerrada com falhas continua exigindo decisao humana; o agente nao
  gera outra tentativa automaticamente por causa do proprio parecer.

## Correcao

A migration M092, versao 1.91.0, habilita humanHandoffsRequired nos workflows com
grafo, preserva suas rotas e nao modifica execucoes, gates ou o Harness. O seed
possui a mesma politica. Novos workflows criados pelo Portal tambem a recebem.

Os dois endpoints de aprovacao adaptam uma pausa legada de etapa encerrada para um
checkpoint de handoff antes de aplicar a decisao. O checkpoint usa a tentativa
existente, sua saida e seu parecer. Nao cria execucao, tentativa ou aprovacao humana.
O destino de avanco e calculado pela mesma politica usada pelo executor MAF.

Ao habilitar a politica numa execucao antiga, a fronteira temporal fica persistida
em humanHandoffPolicyStartedAt. Etapas anteriores permanecem como historico legado,
sem aprovacoes humanas inventadas. A tentativa adaptada e as seguintes exigem
aprovacao humana. Pareceres tecnicos anteriores continuam compondo o resultado final.

## Validacao em 04/11/2026

- 9 testes do dominio aprovados: aprovar versus ajustar, gate inicial, retomada e historico legado.
- 79 testes de aplicacao aprovados: os dois endpoints, decisao repetida, criacao de workflow e checklist.
- 49 testes do executor MAF aprovados, incluindo retomada do desenvolvedor bloqueado
  diretamente no proximo agente, sem executar o desenvolvedor novamente.
- 5 testes de infraestrutura aprovados: BSON, politica e idempotencia das migrations.
- API e Worker recompilados sem erros e iniciados dos diretorios normais do checkout.
- Migration 1.91.0 aplicada em cinco workflows. Todos foram conferidos com a politica habilitada.

DRHOPERACAO-919 foi preservada: mesma execucao
6e0fe5b7-54dc-4b3a-9f4b-e6f6b4b04e9c, mesmas duas tentativas e mesmo gate pendente
antes e depois da atualizacao. Nenhuma decisao humana foi aplicada durante a validacao.
A compatibilidade com a pausa legada sera aplicada quando o humano decidir o gate.
O caminho completo com decisao real no Portal nao foi exercitado nesta validacao,
pois isso consumiria a aprovacao pendente do usuario.

Evidencias operacionais locais: logs/919-before-handoff-deploy.json,
logs/919-after-handoff-deploy.json e logs/service-api-handoff-1.91.stdout.log e
logs/service-worker-handoff-1.91.stdout.log. A verificacao operacional usou logs,
processos, porta TCP e leitura do banco, sem simular uma aprovacao humana.
