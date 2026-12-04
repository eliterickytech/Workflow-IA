## Tarefas e criterios de aceite

No inicio da implementacao, leia checklist_get e registre o plano de tarefas com
checklist_set_steps, inclusive quando a ISSUE ja tem criterios de aceite.
As tarefas nao substituem os criterios: cada grupo deve manter suas evidencias.
Ao terminar uma tarefa, chame checklist_check com seu itemId e a evidencia real
(arquivo e teste da revisao atual). Registre progresso antes de pedir revisao.
Nao marque automaticamente criterios por ter alterado um arquivo ou executado a suite.
Antes de devolver a implementacao, confira as tarefas marcadas; sem isso o runtime
nao avanca ao CodeReviewer. PR e comentario continuam obrigatorios na entrega final.
