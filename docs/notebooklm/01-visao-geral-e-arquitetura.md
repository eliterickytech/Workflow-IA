# Workflow AI: visao geral e arquitetura

Revisao: 18/10/2026. Guia de leitura da implementacao atual.

O Workflow AI coordena atividades de engenharia nos projetos cadastrados. O produto HR PeopleBudget e um dos projetos atendidos; seu MongoDB de negocio e diferente do banco do orquestrador.

A implementacao atual possui Portal React, API ASP.NET Core, Worker MAF e host RAG. O ma-hooks integra sessoes CLI quando o harness esta ligado. O Portal acompanha atividades, decisoes humanas, consumo e conhecimento. A API persiste cadastros e execucoes no MongoDB e disponibiliza integracoes. O Worker encadeia agentes e interrompe o fluxo nos gates configurados.

A divisao Domain, Application, Infrastructure e AgentFramework separa regras, casos de uso, adaptadores e execucao. Web e Shared concentram contratos usados por mais de um host. Nao presuma a existencia de aplicativo desktop no fluxo atual: a configuracao e a operacao descritas nos manuais acontecem pelo Portal e pelas CLIs.

Leia primeiro o manual para entender o operador. Depois consulte Arquitetura, Autenticacao e Atividade, workflow e MAF na documentacao tecnica. O catalogo de endpoints aponta o controller e a linha de cada rota.

## Fontes principais

- [Manual do usuario](../manual/index.html)
- [Documentacao tecnica](../documentacao-tecnica/index.html)
- [Endpoints auditados](../documentacao-tecnica/catalogo-de-endpoints.md)
- [Dicionario do produto](../peoplebudget/database/README.md)

Os manuais concentram os procedimentos e contratos. Este guia nao deve introduzir regra diferente da fonte principal.
