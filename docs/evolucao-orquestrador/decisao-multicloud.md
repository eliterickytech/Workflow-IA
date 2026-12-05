# Decisão proposta: orquestração durável sem prender o produto a uma nuvem

**Estado:** em avaliação. Nenhum provedor escolhido ou contratado. Ver [plano de execução](./README.md).

## Recomendação

Separe duas decisões. **MAF** coordena os agentes e seus passos. O motor durável, se necessário, coordena espera por aprovação, retomada, prazos e estado da execução. **Azure Durable Functions não é necessariamente a melhor opção quando Azure, GCP e AWS têm o mesmo peso.** Vale como referência e opção Azure-first, não como contrato central do produto. Para rodar a mesma orquestração C# em mais de uma nuvem, **Temporal é o primeiro candidato a um piloto**, não a uma adoção imediata. Se o volume e os requisitos ainda não justificarem mais um serviço, permaneça com worker + Mongo reforçados.

| Opção | Onde encaixa | O que custa |
| --- | --- | --- |
| Worker + Mongo (atual) | Instalação local, time pequeno, pouco volume; prioriza UX e rollouts simples. | Retentativas, reconciliação, histórico e retomada precisam de desenho, testes e operação próprios. |
| Temporal (.NET) | Motor comum com workflows, activities e sinais; workers ficam no ambiente escolhido, com serviço gerenciado ou hospedado pela equipe. | Mais uma dependência; operar ou contratar o serviço, planejar versionamento/replay, retenção, região, conectividade e custo. Trocar de nuvem para workers não significa migrar histórico automaticamente. |
| Azure Durable Functions | Cenário Azure-first com atividades C# e eventos externos de aprovação. | Modelo de hospedagem, integração e operação Azure; não usar como API de domínio multicloud. |
| AWS Step Functions Standard | Cenário AWS-first com integrações nativas e espera por callback via task token. | Definição e permissões específicas; não pressupor que a garantia da máquina de estados elimina efeitos duplicados nos serviços chamados. |
| Google Cloud Workflows | Cenário GCP-first com serviços HTTP, conectores e callbacks autorizados via IAM. | Definição e integrações específicas; comparar limites, retenção e preço no volume real. |

## Limites entre componentes

- **Domínio e portal:** contrato versionado de início, estado, aprovação, cancelamento e eventos. A API valida ator e versão da decisão; agentes não aprovam suas próprias ações. Eventos exibidos não são a fonte de verdade do motor.
- **Coordenação:** uma única autoridade de transição por execução. No piloto, selecione o backend no início; execuções antigas continuam no motor original. Se migrar para um motor durável, trate o estado do portal como projeção e evite dois schedulers ou dois donos para o mesmo `executionId`.
- **Atividades do runner:** I/O, MAF/LLM, checkout e efeitos externos fora de lógica reexecutável do motor. Runners associados a projeto e ambiente; credenciais de escopo mínimo, aprovação antes de ações externas, timeout e reconciliação explícitos. Avaliar execução local e em container em separado: código no GitHub não substitui a máquina, o workspace, as CLIs autenticadas nem a política do provedor. Não copiar login pessoal de CLI para serviço compartilhado.
- **Portabilidade real:** reusar código de domínio, protocolos e testes. Persistência histórica, identidade, callbacks, secrets, rede, observabilidade e aprovação são itens que precisam de validação no segundo ambiente. Não construir um motor genérico que esconda diferenças semânticas dos provedores.

## Experimento decisório

1. Rodar o mesmo workflow sintético no worker atual e em Temporal local, sem provisionar nuvem: gerar → aguardar aprovação → efeito simulado com recibo → concluir.
2. Injetar quedas nos pontos antes/depois do efeito, aprovação repetida, indisponibilidade temporária, troca de versão com execução pausada e cancelamento concorrente. Aceite: nenhum efeito duplicado, nenhuma aprovação perdida e nenhuma execução presa sem diagnóstico.
3. Se passar, comparar execução em dois ambientes de teste autorizados usando variantes equivalentes. Registrar tempo de operação, latência de retomada, custo total (compute, execução/eventos, dados, tráfego, suporte), segurança, restauração e capacidade de operar sem o notebook.
4. **Regra de decisão:** ficar local se o perfil essencial resolver a adoção e a taxa de interrupções não justificar o serviço. Escolher Temporal se a portabilidade for requisito confirmado e o piloto mostrar benefício operacional. Escolher uma opção nativa só se houver nuvem predominante e vantagem mensurável nas integrações. Não ativar três motores em produção.

## Fontes primárias

- [Microsoft Agent Framework: checkpoints](https://learn.microsoft.com/en-us/agent-framework/workflows/checkpoints)
- [Azure Durable Task: eventos externos](https://learn.microsoft.com/azure/durable-task/common/durable-task-external-events)
- [Temporal: .NET SDK](https://docs.temporal.io/develop/dotnet) e [opções de implantação](https://docs.temporal.io/production-deployment)
- [AWS Step Functions: padrões de integração e callbacks](https://docs.aws.amazon.com/step-functions/latest/dg/connect-to-resource.html)
- [Google Cloud Workflows: callbacks](https://docs.cloud.google.com/workflows/docs/creating-callback-endpoints)
