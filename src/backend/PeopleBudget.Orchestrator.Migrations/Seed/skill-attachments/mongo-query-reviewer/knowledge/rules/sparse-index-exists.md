# Indice sparse para consultas de existencia

## Use quando

- a query contem `$exists: true` material;
- presenca, `null` e missing ja tiveram sua semantica funcional confirmada;
- o plano ou o indice atual torna a consulta de existencia materialmente cara.

## Principio

Um indice sparse omite documentos que nao possuem o campo e pode responder `$exists: true` com menos trabalho. Isso nao o torna substituto automatico de um indice regular: compatibilidade com os demais shapes e semantica de ausencia continuam decisivas.

## Evidencia util

Quando um candidato sparse puder mudar a decisao:

- indices atuais e suas propriedades;
- Explain confiavel da consulta atual;
- proporcao de documentos com e sem o campo, somente se puder alterar seletividade ou escolha;
- frequencia e volume retornado do shape `$exists: true`;
- consultas materiais que dependem de missing, `null`, sort, unique, partial index ou do mesmo prefixo;
- custo de escrita/storage e sobreposicao com indices existentes.

## Guardrails

- `$exists: true` inclui campos presentes com valor `null`; sparse trata presenca, nao a intencao funcional de valor nao nulo.
- Um indice regular pode ser utilizavel, mas ainda exigir `FETCH`; confirme o custo no plano em vez de inferi-lo apenas pelo key pattern.
- Indice sparse nao contem documentos sem o campo e nao atende automaticamente shapes que precisam encontra-los.
- Nao derive seletividade da mera declaracao de campo opcional.
- Nao recomende sparse se o predicado e os demais shapes materiais nao forem compativeis.
- O reviewer e read-only: nao crie indice para experimentar. Sem evidencia suficiente do candidato, mantenha a recomendacao preliminar.

## Conclusao

Recomende indice sparse somente quando presenca for a semantica desejada, a reducao esperada for material e os workloads concorrentes nao invalidarem o candidato.