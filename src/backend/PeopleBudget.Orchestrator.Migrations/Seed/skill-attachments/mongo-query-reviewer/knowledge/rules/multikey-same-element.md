# Multikey, arrays e semantica de mesmo elemento

## Use quando

- filtros ou sort envolvem caminhos de array;
- multiplos predicados atingem o mesmo array ou campos do mesmo array de documentos;
- a recomendacao cogita compound index com caminhos que podem ser arrays;
- cardinalidade do array pode aumentar custo de indice/escrita.

## Principio

Campo array e candidato a multikey, mas o tipo C# por si so nao confirma o estado dos documentos nem o comportamento real do indice. Quando a conclusao depender disso, confirme `isMultiKey`/`multiKeyPaths` pelo plano real.

## Evidencia util

Quando material:

- intencao funcional de mesmo elemento versus elementos distintos;
- `isMultiKey` e `multiKeyPaths` via Explain confiavel;
- quais campos podem ser arrays no mesmo documento;
- cardinalidade/tamanho maximo do array, somente se puder mudar a decisao;
- arrays vazios, `null` ou ausentes quando a semantica depender disso.

## Guardrails

- Para condicoes que precisam ser verdadeiras no mesmo elemento, avalie `$elemMatch`; sem ele, nao presuma correlacao nem combinacao de bounds no mesmo elemento.
- Antes de recomendar compound index envolvendo mais de um caminho potencialmente array, valide a restricao multikey nos dados.
- Sort em caminho multikey pode exigir sort em memoria conforme bounds e prefixos; exija plano real antes de afirmar suporte pelo indice.
- Arrays maiores podem ampliar quantidade de chaves do indice e custo de escrita; trate isso como risco a validar, nao como causa automatica.

## Nao conclua automaticamente

Nao adicione `$elemMatch` apenas para otimizar e nao trate `IEnumerable<T>` como prova de que todo documento possui array/multikey.
