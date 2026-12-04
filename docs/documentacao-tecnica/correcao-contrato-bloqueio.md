# Retorno bloqueado sem arquivos alterados

## Problema observado

Na execucao `121f77e2-ee9b-45d9-b495-649d71c9745a`, o agente informou bloqueio
de escopo, justificou a pendencia e declarou `arquivos_tocados: []`. O validador
exigia lista nao vazia em qualquer resultado. Isso provocou uma chamada adicional
ao modelo, cujo reparo reescreveu o motivo do bloqueio. A protecao manteve o texto
original, mas a tentativa terminou como contrato invalido.

Os seis testes de produto mencionados nesse retorno sao evidencia relatada pelo
agente naquela execucao; esta correcao nao executa novamente esses testes.

## Regra do contrato

`AgentFieldSpec.EmptyAllowedWhen` configura uma excecao por campo. A migracao M087
(1.86.0) configura `arquivos_tocados` de ExpertDeveloper e FrontendSpecialist:

```json
{
  "field": "entrega_status",
  "value": "bloqueado",
  "evidenceField": "entrega_pendencia"
}
```

O campo continua obrigatorio: sua ausencia permanece invalida. Uma lista vazia
so e aceita com status bloqueado e justificativa nao vazia. Entrega aberta com
lista vazia e contratos de outras listas obrigatorias continuam recusados.
A configuracao e persistida no MongoDB, mantida no seed e preservada na API e no
editor de agentes. Nao ha relaxamento global de campos obrigatorios.

## Reparo parcial

O template versionado `cli-contract-repair.md` recebe somente os campos pendentes.
O modelo pode emitir apenas esse trecho do JSON; o runtime combina os dados e
valida novamente o contrato completo. Campos novos nao solicitados sao ignorados.

Valores originais validos sao preservados. Uma reformulacao de texto livre, como
`entrega_pendencia`, gera aviso na acao de auditoria e nao substitui o original.
Alteracoes de valores fechados de decisao ou de listas de evidencias continuam
provocando recusa: um reparo nao promove bloqueado para aberto, vermelho para verde
nem troca arquivos e URLs. Uma lista de arquivos explicitamente declarada vazia
tambem nao pode ser preenchida pelo reparo para aparentar uma entrega valida.

Quando o retorno bloqueado ja e valido, nao ha segunda chamada ao modelo; o fluxo
recebe o bloqueio e seu motivo original. A atividade continua sujeita ao tratamento
de pendencias e aprovacoes configurado no workflow.

## Evidencias automatizadas

Testes verificam bloqueio justificado sem alteracoes, ausencia de segunda chamada,
recusa sem justificativa, recusa de entrega aberta sem arquivos, preservacao literal
do motivo, reparo parcial, proibicao de promocao de decisao e de arquivos inventados.
O teste da migracao usa MongoDB isolado, verifica repetibilidade, desserializacao
da condicao e preservacao das descricoes personalizadas.

A execucao historica nao e reescrita nem reexecutada pela migracao. A nova regra
vale para as proximas tentativas com o catalogo atualizado.

Validacao em 2026-11-03: build do backend e do frontend aprovados; 5.883 testes
backend aprovados, incluindo os 613 testes AgentFramework repetidos apos o ultimo
ajuste de dependencia da justificativa. A excecao de lista vazia e verificada em
MongoDB isolado e nao exige alterar o contrato dos demais agentes.
A migracao 1.86.0 foi aplicada na base `workflow-ai`; API, RAG e Worker foram
reiniciados nos diretorios normais do projeto. Nenhuma atividade foi disparada
para validar a mudanca; as chamadas ao modelo nos testes sao simuladas.
