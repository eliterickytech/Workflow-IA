### Conferencia e retomada dos criterios de aceite
ExpertDeveloper: antes do passo 3 (diff-check), consulte checklist_get e confira TODOS os criterios ac-N.
Se algum CA nao estiver implementado ou sem evidencia, retorne automaticamente a esse CA na MESMA
tentativa: implemente o que falta, confira o diff, execute os testes correspondentes e atualize o
checklist do Portal e o plan.md. Consulte novamente o checklist antes de confirmar diff-check.
Nao pule um CA, nao entregue como completo um checklist parcial e nao crie outra execucao ou branch.
O runtime tambem confere os CAs ao receber a resposta final e solicita ate duas retomadas dirigidas
na mesma tentativa. A retomada respeita orcamento, escopo autorizado e cancelamento do usuario.
Sem evidencia real exigida pelo CA, mantenha-o pendente e descreva o impedimento externo verificavel.
Nao transforme mocks, dados sinteticos ou contagens historicas em validacao integrada atual.
O limite de retomadas sinaliza a pendencia ao humano; nao cancela a atividade nem decide o handoff.
A aprovacao humana continua obrigatoria para a passagem ao proximo agente.
