# Aplicabilidade dos hooks MongoDB

## Evidencia da DRHOPERACAO-1178

- Atividade: `fc1d450e-4f56-4745-815a-e30fa0c0876d`.
- Execucao: `eba83ee7-96e7-4918-8e7a-180fa1431b59`, workflow `Harness`, agente `Harness`, modo `Cli`.
- Tres bloqueios de `mongo_review_guard`: dois por comando composto e um por identificacao de repositorio/index.
- O commit `ba9e799b9` no `hr-peoplebudget-ui` altera somente tres arquivos TypeScript da mascara decimal e seus testes.
- A telemetria nao preserva os comandos completos; o diretorio exato do terceiro bloqueio nao pode ser reconstituido apenas por esses eventos.
- Diagnostico somente leitura salvo em `data/hr-peoplebudget/out/DRHOPERACAO-1178/evidencias/hooks-diagnostico.json`.

## Causa e correcao

O guard anterior dispensava a revisao por dois nomes exatos de agente frontend.
Com o agente `Harness`, ele aplicava restricoes de commit e exigia metadados MongoDB
antes de verificar os arquivos alterados.

A aplicabilidade agora vem do diff no repositorio alvo. TypeScript, arquivos de
apresentacao, testes e documentacao dispensam a revisao. Alteracoes em repositorios
de acesso a dados ou uso do driver MongoDB continuam exigindo parecer atual.
O nome do agente nao libera nem exige essa revisao.

O alvo considera o diretorio recebido, navegacao estatica com `cd`/`Set-Location`,
opcoes `git -C` e caminhos Git Bash no Windows. Commits compostos e inclusao
automatica de arquivos so recebem as restricoes MongoDB quando o diff pode alterar
acesso a dados. O conteudo anterior tambem e considerado para remocoes.

A mesma classificacao e usada pelo guard, pela linha de base e pelo servico de
revisao. Quando o runtime confirma ausencia de acesso a dados alterado, o item
MongoDB do checklist e marcado como nao aplicavel, com evidencia, sem chamar um
especialista para produzir uma triagem artificial.

## Distribuicao e validacao

- Migration `1.88.0` aplicada: instrucoes e skills corrigidas sem perder personalizacoes.
- A proxima Sincronizacao do Ambiente atualiza as projecoes locais das instrucoes.
- Binario corrigido publicado em `.ai/hooks/bin`; SHA-256 conferido contra o compilado.
- API e Worker do orquestrador recompilados e reiniciados nas pastas habituais.
- 837 testes de hooks aprovados, 1.676 da infraestrutura e 16 do checklist; zero falhas.
- Os cenarios incluem frontend executado como Harness/sem nome, backend sem acesso
  a dados, backend alterado por agente frontend, remocao de acesso MongoDB e caminhos compostos.
- Nenhuma atividade real foi reexecutada para validar esta correcao.
