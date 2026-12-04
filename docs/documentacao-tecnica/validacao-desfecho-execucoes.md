# Validacao e desfecho das execucoes

Revisao dos pontos 5 a 10 da analise da DRHOPERACAO-919. Complementa [preparacao-entrega-implementadores.md](preparacao-entrega-implementadores.md). Nao implementa a ISSUE no produto nem modifica sua execucao historica.

## Contrato e implementacao

Um reparo de contrato corrige somente o formato dos campos. O pedido de reparo vem do template cli-contract-repair do Portal, sem afirmar que o trabalho foi entregue. Campos validos originais sao preservados; uma tentativa de trocar ajustar/bloqueado por entregue gera violacao. O runtime permite um unico reparo, sem repetir automaticamente toda a implementacao por erro de formato.

Se o reparo falhar, a execucao para com o motivo, a saida original e os tokens consumidos. Nao cria um checkpoint de entrega aceita. A quebra de tokens inclui as duas chamadas quando houver medicao; estimativa e custo desconhecido continuam identificados. executionMode=Maf identifica a conducao; usageSource=cli:codex identifica a fonte de uso da CLI, sem contradicao entre os dois.

O aplicador legado de apply_patch nao representa o trabalho realizado diretamente pela CLI. Nesse caminho nao se aplica novamente um patch emitido depois das edicoes. Seu status Skipped informa apenas que o aplicador nao foi usado; nao e evidencia de implementacao ou testes.

## Gates da revisao atual

ExpertDeveloper e FrontendSpecialist informam repository_path no contrato. O runtime confere o caminho do Portal ou um worktree do mesmo git-common-dir, exige a branch da ISSUE e calcula a impressao digital de HEAD, diff e arquivos novos nao ignorados.

Antes de avancar ao proximo agente, executa build e testes no checkout validado. Os runners atendem projetos .NET e scripts build/test de package.json; os testes npm recebem CI=true. Dotnet test exige TRX novo com testes efetivamente executados e sem falhas. Exit code zero sem testes nao e aprovacao.

Build/testes ficam ligados por padrao. Uma configuracao explicita que os desligue produz Skipped e bloqueia a entrega do implementador. Falha, ausencia de comando, checkout incorreto ou mudanca de codigo durante a validacao impedem o avanco automatico. A retomada exige resolver o motivo; nao repete a CLI automaticamente.

O comprovante de validacao guarda checkout e impressao digital. Na conferencia final, mudanca da revisao invalida o comprovante e exige nova validacao. Relatorios de outra execucao ou testes antigos nao atendem esse gate.

## Parecer tecnico e decisao

Os planos com implementacao e ProductOwnerFinal passam a incluir CodeReviewer antes do PO quando essa etapa estava ausente. Os passos e gates existentes sao preservados; a revisao nova nao adiciona aprovacao humana obrigatoria. Os contratos e o template de evidencia sao atualizados por M083 (1.82.0) no Portal.

| Campo estruturado | Efeito canonico |
|---|---|
| verdict=ENTREGUE, parecer=entregue, veredito=aprovado | Delivered |
| parecer=ajustar, veredito=ajustes, gates_status=vermelho | Adjust |
| entrega_status=bloqueado, veredito=reprovado, cancelado | Blocked |

Uma decisao negativa prevalece sobre ENTREGUE contraditorio. Verificadores sem decisao reconhecida param por contrato invalido. O runtime nao deduz aprovacao procurando palavras soltas no relatorio.

Adjust usa a rota de retorno explicitamente cadastrada; sem rota, pausa e informa a configuracao ausente. As rotas de qualidade criadas nesta revisao voltam ao implementador, com teto de tres retornos; fluxos com varios implementadores voltam ao primeiro para rever o conjunto. Blocked pausa no passo que produziu o impedimento. Aprovar o gate retoma o passo pendente; nao aceita automaticamente seu resultado anterior.

O veredito canonico e persistido em finalVerdict. Resultados negativos impedem a conclusao mesmo quando a chamada ao modelo terminou sem erro. Uma tentativa aceita posterior pode substituir a pendencia anterior; os resultados e tokens anteriores permanecem no historico.

Por decisao do operador nesta revisao, SonarQube e opcional e permanece desativado. Sua ausencia, URL/token nao cadastrados ou indisponibilidade nao impedem aprovacao. Essa regra e aplicada na habilidade code-review-quality-gate, nas instrucoes e criterios do CodeReviewer e no template do relatorio. Build, testes, revisao tecnica e checklist permanecem obrigatorios.

## Aprovacao, checklist e tempos

Na ultima execucao auditada, o intervalo entre solicitar e aprovar step-5 foi 1h44min42s. Esse tempo e de espera humana, separado do processamento das chamadas. O Portal passa a mostrar essa duracao nos cards de aprovacao.

Novas decisoes nao podem preceder requestedAt. Havendo divergencia de relogio, o horario observado e preservado em observedDecidedAt, o horario efetivo e normalizado e clockSkewAdjusted sinaliza a inconsistencia. O Portal nao apresenta uma duracao fabricada nesse caso. Registros historicos negativos continuam visiveis com aviso e nao sao reescritos.

Checklist ausente para uma ISSUE ou com itens pendentes impede concluir. A verificacao ocorre antes de Complete e de seu evento terminal. O dominio tambem recusa vereditos negativos na conclusao. Comentarios de tracker descrevem o registro dos PRs e o estado observado, sem afirmar uma conclusao que ainda depende do checklist.

O total da execucao inclui espera e preparacao; a duracao de cada chamada e uma medida distinta. Tokens registrados continuam preservados. costReported=false significa custo desconhecido, e nao gratuidade; custo permanece fora das telas solicitadas.

## Aplicacao e validacao

A migracao confere a ausencia de execucoes de servidor ativas antes de modificar os planos. Preserva campos personalizados, rotas de ajuste existentes e documentos historicos; deve ser idempotente. A validacao usa testes de dominio, runtime, persistencia e componentes, alem de Git, npm e dotnet em repositorios temporarios. Build ou um processo no ar nao sao declarados como prova de entrega da DRHOPERACAO-919.
