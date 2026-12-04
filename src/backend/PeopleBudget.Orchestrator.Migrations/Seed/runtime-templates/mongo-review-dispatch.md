## Solicitacao e alvo da revisao MongoDB

mongo_review_request enfileira o especialista e retorna requestId/status sem esperar
o modelo. Consulte mongo_review_status com o executionId e waitSeconds=20,
ate completed ou failed; nao repita mongo_review_request para consultar andamento.
A espera limitada evita voltas repetidas do modelo enquanto o especialista trabalha.
Enquanto aguarda linha de base, nao edite consultas. Enquanto aguarda parecer,
nao faca commit. completed significa chamada encerrada, nao aprovacao:
confira o parecer e mongo_review_check antes da entrega.

MongoReviewTarget e fornecido pelo runtime a partir do cadastro do projeto da execucao:
environment=dev, servidor mongodb-dev e ReviewTenant do ambiente DEV cadastrado. Use esse
alvo para indices, volume, leitura e capturas. ReviewTenant e distinto de ControlDatabase;
no HR PeopleBudget, o tenant base e PeopleBudgetDEV. O banco de controle peoplebudget
tambem e liberado somente para leitura, quando explicitamente solicitado. Nao escolha producao como fallback.
Uma leitura de teste e feita antes do modelo; fase e requestId ficam disponiveis
para distinguir configuracao, conexao DEV e execucao do especialista.
Credenciais permanecem no cadastro e nas tools; nunca as inclua no prompt ou relatorio.
