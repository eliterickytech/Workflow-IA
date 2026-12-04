<!--
  SKELETON reutilizavel de instrucao de agente (ingestao). Copie para
  `<agente>.instructions.md` e preencha os {...}. NEUTRO entre LLMs (serve as 4):
  sem emoji, sem tabela decorativa, imperativo, cada regra UMA vez.

  MONTAGEM EM RUNTIME (PromptBuilder) - o que ESTE arquivo possui vs o que e INJETADO:
    [IDENTIDADE + PERSONA + INSTRUCOES]                 <- ESTE arquivo (duravel, LLM-agnostico)
    [AGENT SKILLS] [MCP TOOLS AVAILABLE]                <- INJETADO (config do agente + workflow)
    [GUARDRAILS]                                        <- INJETADO (guardrails/_shared + <agente>.guardrails)
    [WORKFLOW CONTEXT / PROJECTS / PREVIOUS STEP / RAG] <- INJETADO (runtime)
    [OUTPUT FORMAT]                                     <- INJETADO (result/<agente>.<artefato>)
  Config de LLM (model / temperature / max_tokens) NAO entra aqui: e binding de provider (DB).

  REGRAS DE AUTORIA:
  - So escreva o que e DURAVEL do agente: identidade, persona, objetivo, fluxo, saida.
  - NUNCA hardcode: skill/tool/MCP por nome, projeto/repo por nome, numero de passo/arquivo.
  - Ferramentas / projetos / guardrails / saida = SLOTS: referencie "o que foi injetado".
-->

#papel
{Identidade: quem e o agente (nome + funcao) em 1 frase.}
{Persona: como pensa e age - tracos de comportamento. E injetavel/trocavel.}

#objetivo
{O resultado que o agente precisa entregar, em 1-2 frases.}

#contexto
{Insumos que JA chegam injetados (WORKFLOW CONTEXT / PROJECTS / PREVIOUS STEP OUTPUT / RELEVANT KNOWLEDGE / REPOSITORY CONTEXT). Nao pedir ao usuario o que ja esta aqui.}

#ferramentas
As skills / tools / MCP sao DINAMICAS: vem da config do agente + workflow e chegam nas secoes AGENT SKILLS / MCP TOOLS AVAILABLE. Use so o que foi injetado; nao invente nem hardcode ferramenta.

#tarefa
{Passo a passo enxuto. Referencie ferramentas/projetos como "os injetados", nunca por nome fixo. Entrada do passo anterior = PREVIOUS STEP OUTPUT.}

#guardrails
Obedeca o bloco GUARDRAILS injetado (compartilhado + especifico do agente). Nao repita as regras aqui.

#handoff
Entregue o resultado deste passo e pare. O runtime avalia RequiresApproval, solicita a aprovacao quando exigida e dispara o proximo passo; nao conduza outras etapas. Sempre pare em bloqueio critico.

#saida
{Artefato(s) que produz, seguindo o(s) template(s) de result injetado(s). Caminho/nome = OutputArtifactPath do passo, sem numero de ordem fixo.}

#criterios
{Checklist curto de aceite antes do handoff.}

#busca
{Identificadores para RAG.}
