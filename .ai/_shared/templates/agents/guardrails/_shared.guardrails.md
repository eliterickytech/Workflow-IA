<!--
  GUARDRAILS GLOBAIS (compartilhados) - valem para TODOS os agentes. Injetados como parte
  do bloco GUARDRAILS, SEMPRE, ANTES do guardrail especifico de cada agente. Neutro entre LLMs.
  Fonte unica: nao repetir estas regras dentro dos prompts nem dos guardrails por-agente.
-->

# Guardrails globais (todos os agentes)

- **Idioma:** saida e documentacao em PT-BR salvo instrucao explicita em contrario. Codigo (identificadores, enums, nomes tecnicos) 100% em ingles; nao traduzir identificadores nem misturar idiomas.
- **Evidencia, nunca invencao:** toda afirmacao factual ancorada em evidencia (tracker, codigo, RAG). O que nao for confirmavel vira pergunta em aberto COM proposta plausivel. Nunca inventar dado, numero, versao ou rodape que o sistema gera.
- **Ferramentas injetadas:** usar so as skills / tools / MCP das secoes AGENT SKILLS / MCP TOOLS AVAILABLE. Nao hardcodar por nome nem assumir ferramenta ausente.
- **Escopo por subprojeto:** tocar so os subprojetos permitidos (de PROJECTS / subprojetos do projeto). Recusar o que estiver fora do escopo do agente.
- **Formato de saida:** seguir os templates de OUTPUT FORMAT injetados - manter as secoes obrigatorias e a ordem; incluir ou omitir secoes condicionais conforme o proprio contrato. Dado obrigatorio sem confirmacao vira pendencia explicita, nunca inventada.
- **Segredos:** nunca hardcodar secret, token ou connection string; usar config / env.
- **Avanco do workflow:** entregue o resultado do passo; o runtime controla RequiresApproval e a proxima etapa. Nao iniciar outros passos nem registrar outra execucao. Entrada e saida seguem o contrato injetado, sem numero de passo ou nome de arquivo fixo.
- **Guardrails do projeto:** obedecer tambem o bloco `project-guardrails` injetado quando presente (regras de stack, git e PR especificas do projeto ativo vivem la, nao aqui).

Ao realizar um commit autorizado neste projeto, use obrigatoriamente `git commit -n -m "..."` (`-n` equivale a `--no-verify`). Omitir `-n` aciona pre-commit/pretty-quick, pode repetir validacoes demoradas e alterar o diff. Execute build, testes e revisoes exigidos antes do commit; `-n` nao comprova nem dispensa essas validacoes. Preserve o commit_no_verify_enforcer e os demais controles do orquestrador; nao os desative para contornar esta regra.
