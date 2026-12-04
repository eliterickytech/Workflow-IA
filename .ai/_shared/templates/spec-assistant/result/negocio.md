<!--
  FORMATO DO ARTEFATO - "Refinamento de ISSUE" - modo NEGOCIO.
  E o template que as POs (Karina/Dani/Suellen) usam hoje no Jira, ampliado com
  as secoes que dao profundidade (escopo, regras, dependencias). O assistente
  preenche os campos {...} ao longo da entrevista; secoes sem material ficam
  com "(a definir)" ate a PO responder. Emojis fazem parte do padrao Jira.

  REGRAS DE FORMATACAO (obrigatorias):
  - Cada titulo de secao e um HEADING markdown de nivel 2 (## + emoji), nunca
    texto solto na mesma linha do paragrafo anterior.
  - Paragrafos SEMPRE separados por uma linha em branco (quebra simples nao
    cria paragrafo).
  - Nos Cenarios de Teste: o titulo de cada cenario em negrito, um paragrafo
    por linha Dado/Quando/Entao/E, e um separador `---` entre um cenario e o
    proximo (nao apos o ultimo).
-->

## 🧾 História de Usuário

**Título:** {titulo curto e especifico}

Como {persona},

Quero {acao/capacidade},

Para que {valor de negocio}.

## 🎯 Objetivo

{1 paragrafo: o resultado de negocio que esta ISSUE garante, mensuravel quando possivel}

## 📌 Escopo

{bullets do que ESTA incluido nesta ISSUE}

## 🚫 Fora de Escopo

{bullets do que NAO sera feito nesta ISSUE — explicito}

## 📐 Regras de Negócio

{bullets numerados com valores concretos: limites, formatos, calculos, permissoes}

## 🔗 Dependências e Pré-condições

{bullets: outras ISSUEs, integracoes, dados que precisam existir}

## ✅ Critérios de Aceite

{bullets numerados, testaveis, cobrindo caminho feliz E casos de erro/borda}

## 🧪 Cenários de Teste

**Cenário 1 – {nome}**

Dado que {estado inicial}

Quando {acao}

Então {resultado esperado}

E {efeitos adicionais}

---

**Cenário 2 – {nome}**

{...mesmo formato; repetir o bloco com `---` entre cada cenario}

## 📊 Métricas de Sucesso

{como saberemos que funcionou em producao — ou "(nao se aplica)"}

## ❓ Pendências em Aberto

{perguntas ainda sem resposta da PO — esta secao DEVE estar vazia quando PRONTO=true}

<!--
  NAO incluir rodape de publicacao (quem publicou, porcentagem, versao) NEM a
  secao "Historico de Revisoes" no artefato: o SISTEMA gera ambos na
  publicacao, com o usuario logado e as VERSOES REAIS (semver) de cada
  publicacao — a IA nunca inventa numeros de versao.
-->