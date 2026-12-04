# Configuracao pessoal e execucao local

A fila compartilhada permitia que outro host assumisse uma execucao iniciada no Portal local. O driver LocalWorker transporta a maquina e a conta do processo da API; o claim atomico exige ambos. Workers antigos que filtram apenas Worker nao capturam essa nova fila. Retomadas pelo Portal atualizado preservam ou recebem afinidade local.

Os caminhos de CLI sao relidos do usuario e do projeto no Portal a cada resolucao, sem cache hidratado no inicio do Worker. Ausencia ou inacessibilidade informa host e caminho. Descoberta por PATH fica restrita a chamadas sem usuario identificado. O processo continua usando sua conta do sistema operacional.

M080 (1.79.0) cria o indice da fila local. O codigo da correcao, antes presente apenas no commit 4ff17ee5 fora de develop, foi incorporado a revisao dos implementadores. A migracao ja estava aplicada no banco; isso sozinho nao comprovava que o Worker usava o codigo correspondente.

A resolucao do repositorio do produto, as habilidades de branch/PR e as verificacoes desta revisao estao em [preparacao-entrega-implementadores.md](preparacao-entrega-implementadores.md).

Nenhuma destas alteracoes reexecuta atividades existentes. A validacao de uma atividade inteira pelo Portal deve ser distinguida de build, testes e verificacoes dos cadastros.
