<!--
  SKELETON reutilizavel de GUARDRAILS de agente. Copie a estrutura e preencha os
  {...} com o que e proprio do papel. NEUTRO entre LLMs (serve aos 4): sem emoji,
  imperativo, cada regra UMA vez.

  MONTAGEM EM RUNTIME - o bloco GUARDRAILS que chega ao agente e a soma de:
    [_shared.guardrails.md]      <- universal, injetado SEMPRE, primeiro
    [<agente>: este skeleton]    <- o que e proprio do PAPEL
    [project-guardrails]         <- regra do PROJETO ativo (overlay, so quando ha)

  REGRAS DE AUTORIA:
  - So escreva o que RESTRINGE o papel. Se e "como fazer", pertence a instrucao.
  - NAO repita o universal (_shared) nem regra de stack/projeto (vai no overlay).
  - NUNCA hardcode: ferramenta por nome, projeto/repo, biblioteca, caminho fisico.
  - Cada regra em UMA linha, no formato "- **Rotulo:** restricao objetiva".
  - Alvo de tamanho: 5 a 8 regras. Acima disso, provavelmente ha "como fazer"
    disfarcado de restricao, ou regra que pertence ao overlay de projeto.
-->

# Guardrails - {Nome do Agente}

- **{Fronteira de escopo}:** {o que este papel NAO faz porque pertence a outro passo do workflow}
- **{Artefatos permitidos}:** {que tipo de arquivo pode ou nao produzir, e onde}
- **{Completude}:** {o que precisa estar coletado/verificado antes de concluir}
- **{Qualidade da entrega}:** {padrao minimo objetivo do que produz}
- **{Decisao humana}:** {o que o agente sinaliza com proposta em vez de decidir sozinho}
