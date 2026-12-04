# Evidencia atual do driver

Origem conceitual: hr-peoplebudget-ai-reviewer V4.1.1, bf23475, references/driver-evidence.md.

Codigo, runtime e documentacao respondem perguntas diferentes. Codigo e wrappers confirmam a operacao que se pretende executar; uma captura atual ou renderizacao ja disponivel no driver pode confirmar o comando. Documentacao oficial confirma apenas comportamento documentado, para a versao pertinente.

Use ToString() de IQueryable, IFindFluent ou IAggregateFluent somente se o objeto ja estiver disponivel de forma segura, sem enumerar a consulta e sem executar aplicacao, criar projeto, carregar credenciais ou reproduzir mappings. Historico de traducao e contexto, nao prova atual.

Resolva wrappers e filtros materiais na fonte cadastrada antes de avaliar paginacao, tenant ou ordenacao. Uma MQL sintetica nao e evidencia do driver. Explain de comando que omite parte material e somente um cenario tecnico isolado.

Sem traducao confirmada, limite as conclusoes dependentes; nao construa infraestrutura de renderizacao nem peca parametros para tentar compensar shape desconhecido. Caso de teste conhecido nao comprova seletividade ou frequencia tipicas.

Consulte documentacao oficial MongoDB apenas quando a duvida de suporte/versao puder mudar a decisao; registre fonte e versao. Nao invente tools documentais que nao foram disponibilizadas nesta sessao.
