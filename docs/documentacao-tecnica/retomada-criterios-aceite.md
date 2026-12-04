# Conferencia e retomada dos criterios de aceite

O ExpertDeveloper define o plan.md no item 2 e solicita aprovacao humana antes do item 3.
O gate aparece dentro do item 2 da etapa. O usuario seleciona quais CAs seguem no escopo.
Quando quatro de cinco estao implementados, a selecao inicial propoe os quatro implementados;
em um plano novo, propoe todos para desenvolvimento. A decisao explicita do humano prevalece.

A aprovacao registra o usuario, data, gate e snapshot dos CAs. Os nao selecionados continuam
visiveis e pendentes fora do escopo; nao sao marcados como sucesso ou nao aplicaveis.
O gate retoma o ExpertDeveloper na mesma execucao, antes de passar ao CodeReviewer.
A continuacao preserva as evidencias de branch e plano do checkpoint aprovado. Mudanca no
snapshot invalida uma decisao atrasada. O agente nao pode aprovar nem ampliar o escopo.

O ExpertDeveloper deve consultar o checklist antes do passo 3 (diff-check). Cada criterio
ac-N INCLUIDO NO ESCOPO APROVADO precisa de implementacao e evidencia verificavel. A confirmacao de diff-check recusa
criterios pendentes e identifica seus IDs e titulos para orientar a correcao. A mesma pre-condicao
vale para registrar erro: succeeded=false nao permite avaliar antecipadamente diff-check,
mongo-review, pull-request ou tracker-comment. Esses itens permanecem Pending ate os CAs serem atendidos.
O dominio confere a regra novamente dentro da escrita com concorrencia otimista, alem da
validacao inicial do servico. A recusa nao grava evidencia nem altera o plan.md.

Ao receber uma resposta final do desenvolvedor, o runtime le novamente o checklist persistido.
Se houver CAs pendentes DENTRO DO ESCOPO APROVADO, solicita a retomada dirigida desses CAs na mesma conversa e tentativa,
preservando executionId, stepRunId, repositorio e evidencias anteriores. Depois de cada retorno,
consulta novamente todos os criterios. Tokens, custo e tempo reportado acumulam na tentativa.

A retomada admite ate duas correcoes adicionais, respeitando cancelamento e orcamento.
Um impedimento externo continua explicito e pendente: mocks, massa sintetica e contagens
historicas nao substituem evidencia real quando o CA exige uma exportacao integrada atual.
Esgotar as retomadas nao aprova um CA, nao cancela a atividade nem decide pelo usuario.
O gate humano permanece obrigatorio antes de passar ao proximo agente.

Os textos sao versionados em `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/runtime-templates/`:
`acceptance-criteria-policy.md` define a regra e `acceptance-criteria-rework.md` orienta a retomada.
A migration `M097_AcceptanceCriteriaRework` (1.96.0) publica os textos no catalogo e no agente,
preservando personalizacoes, execucoes existentes e decisoes de aprovacao.
A migration `M098_AcceptanceCriteriaSequence` (1.97.0) complementa a instrucao com a ordem
obrigatoria, preservando texto personalizado e o historico existente.
A migration `M099_AcceptanceScopeApproval` (1.98.0) publica o gate do plano e a prevalencia
do escopo escolhido pelo humano nos agentes, skills e template de retomada.

Validacao automatizada: CA-01 pendente com os demais concluidos; correcao dirigida e rechecagem;
mesmo executionId e stepRunId; consumo acumulado; limite de retomadas e orcamento;
agentes de revisao sem repeticao do desenvolvimento; diff-check permitido somente apos os CAs;
migration idempotente sem alterar gates e execucoes existentes.
O teste integrado da sequencia usa a tool nativa real, o servico, persistencia MongoDB isolada
e o escritor real de plan.md: 4/5 CAs marcados e ac-1 pendente recusam sucesso e erro nos
quatro itens posteriores. Apos atender ac-1, o passo 3 pode ser confirmado na mesma tentativa.
Com o gate do plano, uma aprovacao humana explicita de ac-2 a ac-5 permite conferir somente
esses quatro, mantendo ac-1 pendente e excluido. O teste integrado passa pelo handler real do
gate, servico, MongoDB isolado e plan.md. Aprovacao de todos os cinco continua exigindo ac-1.
