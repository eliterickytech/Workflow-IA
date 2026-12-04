# Base de dados HR PeopleBudget - guia para agentes

Descritivo funcional e estrutural do MongoDB do produto **HR PeopleBudget**, escrito para
ser consumido por agentes de IA que acessam a base via MCP.

O objetivo e simples: quando um agente precisar responder "onde esta o dado X?", "o que
significa esse campo?" ou "como ligo essa colecao naquela?", a resposta tem que estar aqui
e nao em uma inferencia sobre nomes de campo.

Revisao: 18/10/2026. O levantamento atual usa analise sintatica dos checkouts; nao consulta dados de clientes.

- [Campos e indices auditados](05-campos-e-indices-auditados.md)
- [Enumeradores auditados](06-enumeradores-auditados.md)
- [Diferencas em relacao ao catalogo anterior](07-diferencas-do-catalogo.md)

## Ambiente coberto

| Item | Valor |
|---|---|
| Escopo | Codigo dos seis repositorios locais do produto; sem consulta a tenant nesta revisao |
| Database do tenant | `tenant{TenantIdApp sem hifens}` |
| Database de controle | `peoplebudget` (cadastro de tenants e relacionamentos B2B) |
| Declaracoes no criador de indices | 135 de tenant + 5 de controle; nao equivale ao total de colecoes existentes |

O nome do database do tenant e derivado do id do tenant no RAC:
`$"tenant{TenantIdApp.ToString().Replace("-", "")}"`
(ver `TenantInformation` em `hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/TenantInformation.cs`).
O isolamento principal e por database de tenant. O formato de cada documento depende da entidade e do serializer; nao presuma campos pelo nome da colecao.

## Como esta organizado

| Arquivo | Conteudo |
|---|---|
| [01-convencoes.md](01-convencoes.md) | **Leia primeiro.** Tipos, campos herdados por toda entidade, CSUUID, soft delete, historico, TTL, denormalizacao. |
| [02-catalogo-collections.md](02-catalogo-collections.md) | Declaracoes atuais no criador de indices, entidades encontradas e quantidade de indices. |
| [03-er-visao-geral.md](03-er-visao-geral.md) | Diagramas ER (Mermaid): visao geral e por dominio. |
| [dominios/](dominios/) | Guias funcionais por dominio; campos atuais centralizados no catalogo auditado. |

Dominios:

| # | Arquivo | Escopo |
|---|---|---|
| 01 | [organizacao-e-cadastros.md](dominios/01-organizacao-e-cadastros.md) | Grupo de empresas, empregador, estabelecimento, departamento, centro de custo, funcao, nivel de carreira, sindicato |
| 02 | [pessoas-e-contratos.md](dominios/02-pessoas-e-contratos.md) | Pessoa, funcionario, dependente, afastamento, lideranca, requisicoes de RH |
| 03 | [contabilizacao.md](dominios/03-contabilizacao.md) | Plano de contas, lote contabil, lancamentos, itens contabeis, classes de valor, rubricas |
| 04 | [ciclo-orcamentario.md](dominios/04-ciclo-orcamentario.md) | Ciclo, etapas, premissas, alocacoes orcamentarias, base de referencia, controles e travas, ponte e conciliacao |
| 05 | [simulacao-gerencial.md](dominios/05-simulacao-gerencial.md) | Simulacao gerencial, vagas, curvas, acoes salariais, colaboradores |
| 06 | [simulacao-planejamento.md](dominios/06-simulacao-planejamento.md) | Simulacao de planejamento, percentuais de turnover e ferias |
| 07 | [motor-de-calculo.md](dominios/07-motor-de-calculo.md) | Filas e estado do formulador (worker-formulator) |
| 08 | [importacoes-e-cargas.md](dominios/08-importacoes-e-cargas.md) | Importacoes de arquivo, mensageria de importacao, data load da HR Platform |
| 09 | [exportacoes-e-consolidacao.md](dominios/09-exportacoes-e-consolidacao.md) | Fila de exportacao, consolidacao de cenarios, central de processamento, billing |
| 10 | [beneficios-e-tabelas-indice.md](dominios/10-beneficios-e-tabelas-indice.md) | Planos de beneficio, tabelas de indice e suas composicoes |
| 11 | [seguranca-parametros-e-integracao.md](dominios/11-seguranca-parametros-e-integracao.md) | Perfis, permissao de dado, parametros globais, auditoria, integracao HR Platform e B2B |

## Fonte da informacao

Tudo aqui foi levantado **do codigo-fonte**, nao de amostragem do banco:

| Fonte | O que forneceu |
|---|---|
| `hr-peoplebudget-library` (`SharedDomain/Entities`, `SharedDomain/ValueObjects`) | Entidades e campos da maioria das colecoes, com a documentacao XML dos campos |
| `hr-peoplebudget-management` (`Domain/Entities`) | Entidades exclusivas do modulo de gestao |
| `hr-peoplebudget-worker-product` (`Domain/Entities`) | Entidades de processamento de produto |
| `hr-peoplebudget-worker-formulator` (`Domain/Entities`) | Entidades do motor de calculo |
| `hr-peoplebudget-migrations` (`Indexes/MongoIndexCreation.cs`) | Declaracoes de colecoes com indices; colecoes sem indice podem ser criadas por repositorios |

O nome da colecao e sempre o **nome da classe da entidade** - regra unica em
`MongoDbRepositoryAsync`: `database.GetCollection<TDocument>(typeof(TDocument).Name)`.

## Limitacoes conhecidas

- Quatro colecoes aparecem na criacao de indices mas nao tem entidade correspondente nos
  seis repositorios analisados: `Position`, `Registration`, `FileRead` e
  `AuthorizationUsePersonalDataLog`. Estao documentadas com o que os indices revelam e
  marcadas como **sem mapeamento no codigo atual**.
- O conteudo nao foi confrontado com os dados reais do tenant. Colecao fora do catalogo de indices pode existir por persistencia generica ou versao diferente; confirmar o repositorio e o ambiente.
