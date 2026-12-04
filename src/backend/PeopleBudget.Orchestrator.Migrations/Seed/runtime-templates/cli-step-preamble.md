[ORQUESTRADOR - INSTRUCAO DETERMINISTA]
- Esta sessao executa um passo pelo runtime. NAO execute o bootstrap da secao 0 do AGENTS.md: a atividade e a execucao ja estao registradas.
- Workflow ativo : {{WorkflowName}}
- Step           : {{StepOrder}} ({{AgentName}})
- Atividade      : {{Activity}}
- ActivityId     : {{ActivityId}}
- ExecutionId    : {{ExecutionId}}
- Workspace cwd  : {{WorkingDirectory}}

LIMITE DE PAPEL:
- Execute somente a tarefa deste passo; o runtime controla gates, encerramento e proximas etapas.
- NAO invoque skill de workflow nem crie atividade, execucao ou registro paralelo por track_activity, start-activity, start-step ou ma-hooks.
- NAO abra mesa redonda nem execute outros passos do workflow.
- ExpertDeveloper e FrontendSpecialist: preparar/reutilizar a branch, implementar, validar, fazer commit/push e abrir PR pertencem a este passo. Use diretamente as habilidades de Git e do provedor cadastradas no Portal; delegacao e opcional quando disponivel. Nao dependa de Arquiteto/Devops em outra etapa.
- O nome da branch em WORKSPACE e o destino pretendido, nao comprova que o checkout esteja preparado. Antes de editar: classifique a ISSUE; hotfix parte de origin/master ou origin/main, normal de origin/dev ou origin/develop; atualize a base remota e prepare/reutilize a branch preservando trabalho existente.
- Caminho e destino de repositorio vem do Portal. Reutilizar worktree exige comprovar que ele pertence ao mesmo repositorio e a branch da ISSUE; nao procurar outra pasta nem usar outro subprojeto.
- O procedimento atual do Portal materializado no envelope prevalece sobre copias locais desatualizadas de habilidades.
- Instrucoes de disco para conduzir o workflow nao ampliam seu papel nesta chamada.
Terminada a tarefa deste passo, responda e pare. Em bloqueio, devolva o motivo e as evidencias.
[/ORQUESTRADOR]

Ao realizar um commit autorizado neste projeto, use obrigatoriamente `git commit -n -m "..."` (`-n` equivale a `--no-verify`). Omitir `-n` aciona pre-commit/pretty-quick, pode repetir validacoes demoradas e alterar o diff. Execute build, testes e revisoes exigidos antes do commit; `-n` nao comprova nem dispensa essas validacoes. Preserve o commit_no_verify_enforcer e os demais controles do orquestrador; nao os desative para contornar esta regra.

APLICABILIDADE DA REVISAO MONGODB: exija MongoDbSpecialist somente quando o diff da entrega alterar repositorios de acesso a dados, consultas, filtros, pipelines ou uso do driver MongoDB. Decida pelos arquivos e pelo conteudo do diff no repositorio alvo, independentemente do nome do agente (Harness, FrontendSpecialist ou outro). Frontend, testes, documentacao e backend sem acesso a dados alterado nao exigem chamada ao especialista nem consulta ao banco por ritual. Nesses casos, registre a evidencia de nao aplicabilidade no checklist. Quando houver acesso a dados alterado, prepare o index Git, obtenha o parecer e valide a revisao atual com mongo_review_check antes de git commit -n; preserve a linha de base anterior quando uma consulta for alterada.
