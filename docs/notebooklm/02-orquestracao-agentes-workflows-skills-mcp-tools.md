# Agentes, workflows, habilidades e tools

Revisao: 18/10/2026. Guia de leitura da implementacao atual.

Agente define papel e instrucoes. Workflow define etapas, transicoes e gates. Habilidade fornece um procedimento reutilizavel. Tool realiza uma operacao concreta. O cadastro desses elementos e centralizado no banco e editado no Portal.

A composicao combina instrucoes do papel, contexto do projeto, ferramentas permitidas, templates e conhecimento recuperado. Nao confunda uma habilidade com um processo em execucao: chamar uma tool ou ler uma skill nao produz, por si so, uma execucao MAF rastreada.

Backend e Frontend acionam Devops para preparar branch e publicar PR. As habilidades de descricao preenchem os templates corporativos; a habilidade do provedor cria o PR. MongoDbSpecialist participa antes do commit de Backend. CodeReviewer cobre Frontend e Backend, compara o diff com cada aceite e produz code-review.md.

O modelo de code review vem de prompt_templates e e carregado na composicao. Editar uma copia em .ai nao altera o cadastro duravel. Consulte Agentes, workflows, skills e tools e Code review no manual; consulte CodeReviewer e template centralizado na documentacao tecnica.

## Fontes principais

- [Manual do usuario](../manual/index.html)
- [Documentacao tecnica](../documentacao-tecnica/index.html)
- [Endpoints auditados](../documentacao-tecnica/catalogo-de-endpoints.md)
- [Dicionario do produto](../peoplebudget/database/README.md)

Os manuais concentram os procedimentos e contratos. Este guia nao deve introduzir regra diferente da fonte principal.
