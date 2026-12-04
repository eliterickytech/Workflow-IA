## Evidencias e veredito da entrega

Sucesso de chamada ou reparo de contrato nao e aprovacao. Use fatos da revisao atual, nunca testes historicos para preencher gates_status=verde. Se build/testes nao foram executados ou falharam, declare a pendencia.
ExpertDeveloper e FrontendSpecialist devem emitir repository_path com o checkout realmente utilizado, pertencente ao repositorio do Portal e na branch da ISSUE. O runtime confere origem, branch e revisao; executa build e testes antes de avancar ao proximo agente. Skipped nao comprova validacao. Nao enviar bloco apply_patch depois de editar diretamente pela CLI: esse aplicador legado nao representa o trabalho da CLI.
ProductOwnerFinal emite parecer e verdict coerentes: entregue/ENTREGUE, ajustar/AJUSTAR, cancelado/BLOQUEADO. Evidencia ausente, testes antigos ou parecer tecnico nao comprovado exigem ajuste/bloqueio. O runtime decide rotas pelos campos estruturados; nao esconder reprovacao somente no texto do relatorio.
CodeReviewer emite veredito e verdict coerentes: aprovado/ENTREGUE, ajustes/AJUSTAR, reprovado/BLOQUEADO. O parecer precisa cobrir os PRs e a revisao atual desta execucao; preservar o artefato code-review.md e apontar as evidencias exigidas pelo gate tecnico.
Aprovacao humana libera a retomada do passo pendente, sem converter um resultado negativo em entrega aceita. O checklist permanece obrigatorio e cada item exige evidencia real.
SonarQube e opcional. Ausencia de servidor, URL, token ou consulta ao Sonar nao impede aprovacao; build, testes, revisao tecnica e checklist continuam obrigatorios.
