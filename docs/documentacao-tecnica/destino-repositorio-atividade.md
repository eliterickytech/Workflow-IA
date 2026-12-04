# Destino do repositorio da atividade

## Falha confirmada na DRHOPERACAO-919

A atividade 5ba5496a-21e6-4f86-8e12-d8345f50d5ce foi criada sem subprojetos. A
execucao b06d036e-f42d-4e83-a6d6-1114a47bac76 recebeu projects vazio. O cadastro
global do ExpertDeveloper tinha subProjectScope=Management; o resolvedor aplicou
esse padrao antes de montar o prompt e iniciou a CLI no management. Os caminhos
do dono da execucao para Management e Worker-Products estavam corretos no banco.

## Comportamento corrigido

- O resolvedor nao usa o escopo do agente para escolher um repositorio quando
  a atividade nao informou destino. Um subprojeto ja explicitamente vinculado
  ao workspace pode ser reutilizado; seu caminho e consultado de novo no cadastro
  atual do dono da execucao.
- Quando ha um unico destino da atividade, ele prevalece sobre o padrao do agente.
- Workflows que comecam com ExpertDeveloper, FrontendSpecialist ou CodeReviewer
  pedem a selecao humana do destino antes de enfileirar. A API valida a mesma regra.
- A janela de execucao mostra os subprojetos e grava a selecao na atividade antes
  do disparo. Analise e extracao que nao comecam com desenvolvimento continuam
  podendo iniciar sem repositorio.
- A preparacao de cada etapa de implementacao e revisao exige um destino resolvido;
  nao entrega outro diretorio a CLI. Isso valida o destino, sem aprovar ou rejeitar
  uma atividade no lugar do usuario.
- A tela ao vivo mostra o destino atual da atividade. O historico das etapas
  continua registrando o que foi efetivamente executado naquela tentativa.

## Cadastro e aplicacao

A migration M095, versao 1.94.0, remove somente o padrao Management de
ExpertDeveloper e preserva os demais campos e escopos personalizados. O seed
agents.json recebe o mesmo ajuste. A migration foi aplicada na base workflow-ai.

Por solicitacao do operador, a atividade DRHOPERACAO-919 acima foi vinculada ao
subprojeto Worker-Products pelo repositorio de dominio. O caminho ativo do dono
foi conferido antes da escrita. A execucao ja estava Completed desde 11:57 de
05/11/2026; nao foi reaberta nem teve seu historico, aprovacao ou resultado alterados.
Nenhuma nova execucao foi criada por esta correcao.

## Validacao

- 12 testes de infraestrutura: alvo da atividade sobre o padrao Management,
  ausencia e ambiguidade de destino, leitura atual dos caminhos do dono,
  repositorio indisponivel e migration idempotente.
- 65 testes de comandos de atividade, incluindo a validacao antes de enfileirar.
- 17 testes do runtime: o prompt e o backend recebem o mesmo workspace resolvido.
- 28 testes do Portal: selecao persistida antes do disparo, ausencia de selecao
  implicita de Management e navegacao para a tela ao vivo.
- Conferencia com o cadastro real: o resolvedor recebeu o destino Worker-Products
  e, mesmo com o antigo escopo Management informado, devolveu o caminho ativo do
  dono para worker-product. Nenhum agente ou CLI foi iniciado nessa verificacao.
- Build do Portal aprovado. API e Worker atualizados do checkout principal.

Evidencias locais: logs/919-workspace-routing.json, logs/919-target-binding.log,
logs/919-routing-migration.log e logs/919-routing-*-tests.log.
O workflow do produto nao foi reexecutado automaticamente como parte da validacao.
