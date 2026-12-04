# Conhecimento, BM25 e recuperacao hibrida

Revisao: 18/10/2026. Guia de leitura da implementacao atual.

RAG significa recuperar evidencias para compor a resposta. No fluxo atual, as duas familias pesquisaveis sao documentacao e memoria de execucao. Padroes de solucao e playbooks sao cadastros curados separados; nao descreva quatro familias vetoriais ativas.

Antes do desenvolvimento, o fluxo com harness ou o servidor prepara fontes do projeto e recupera a ISSUE com sua descricao. A composicao do agente inclui a recuperacao obrigatoria. Falha ou atualizacao parcial interrompe a preparacao; ausencia de correspondencia e registrada como no_matches.

Quando disponiveis, BM25 e vetores sao combinados por rankFusion ou fusao de rankings no cliente. Sem embeddings, a infraestrutura pode buscar por termos. O caminho real precisa aparecer no resultado. O codigo da branch e pesquisado diretamente para localizar arquivos; nao existe indexacao vetorial integral do codigo neste fluxo.

Cada fonte precisa de projeto conhecido ou compartilhamento explicito. Consulta, cache, detalhe de documento e indicadores seguem esse escopo. A reindexacao incremental usa hash, chunks e dimensao; o vetor esperado tem 1024 dimensoes. Veja Preparacao do conhecimento no manual e as secoes de recuperacao e isolamento na documentacao tecnica.

## Fontes principais

- [Manual do usuario](../manual/index.html)
- [Documentacao tecnica](../documentacao-tecnica/index.html)
- [Endpoints auditados](../documentacao-tecnica/catalogo-de-endpoints.md)
- [Dicionario do produto](../peoplebudget/database/README.md)

Os manuais concentram os procedimentos e contratos. Este guia nao deve introduzir regra diferente da fonte principal.
