# Custo de escrita quando o documento retornado nao e necessario

## Use quando

- o codigo usa `findOneAndUpdate`, `findAndModify` ou equivalente;
- o caller nao consome o documento anterior ou posterior retornado;
- frequencia, tamanho dos documentos ou topologia tornam o custo adicional potencialmente material.

## Principio

Operacoes que atualizam e retornam um documento possuem contrato e custo diferentes de uma atualizacao que retorna apenas o resultado da escrita. Quando retryable writes se aplicam, a implementacao pode exigir trabalho adicional relacionado a imagem do documento. Trocar a operacao so e seguro quando o retorno e as demais garantias realmente nao sao necessarios.

## Evidencia util

Quando a escolha da operacao puder mudar a decisao:

- uso efetivo do valor retornado em todos os callers materiais;
- opcoes como sort, projection, upsert, retorno before/after, sessao e transacao;
- frequencia, tamanho dos documentos e problema observado;
- topologia, retryable writes e versao do servidor/driver somente quando forem materiais;
- documentacao oficial da versao aplicavel para sustentar o custo especifico;
- targeting e indices atuais para separar custo de localizacao do custo da operacao.

## Guardrails

- Nome de metodo nao prova que o retorno seja inutil; confirme os callers materiais.
- `findOneAndUpdate` pode ser necessario para obter atomicamente a imagem anterior/posterior ou selecionar por sort. Preserve essas garantias.
- Nao atribua latencia a retryable writes ou copia de documento sem confirmar aplicabilidade e materialidade.
- Nao prometa que `updateOne` sera mais rapido sem medicao comparavel.
- Diferencas de versao do servidor e do driver podem alterar opcoes disponiveis; consulte documentacao apenas quando isso mudar a recomendacao.
- Nao confunda o objeto de resultado de `updateOne` com o documento atualizado.

## Conclusao

Se o retorno estiver comprovadamente sem uso e o custo adicional for material, recomende avaliar a operacao de update equivalente que preserve filtro, selecao, atomicidade e opcoes necessarias. Caso contrario, omita a micro-otimizacao.