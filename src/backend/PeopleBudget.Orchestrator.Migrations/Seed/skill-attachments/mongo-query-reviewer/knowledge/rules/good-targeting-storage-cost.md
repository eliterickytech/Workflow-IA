# Bom targeting com custo de storage/fetch

## Use quando

- `keysExamined`, `docsExamined` e `nReturned` parecem bons;
- ainda existe latencia relevante;
- documentos/projecoes sao grandes ou storage pode dominar;
- recomendacao corre risco de culpar o indice sem evidencia.

## Principio

Targeting mede uma parte do custo. Fetch de documentos grandes, descompressao, working set, cache e I/O podem dominar mesmo quando o indice localiza os documentos corretamente.

## Evidencia util

- storage/tamanho da collection ja coletado no baseline;
- projecao efetiva;
- tamanho medio/shape somente se material e disponivel com baixo custo;
- Explain para distinguir IXSCAN/FETCH quando confiavel.

## Nao conclua automaticamente

Nao declare indice perfeito, entao o banco nao e o problema nem precisa de outro indice apenas pelos ratios.

## Recomendacoes

Considere projecao menor, modelo de documento ou separacao de dados apenas quando a evidencia apontar custo de fetch/storage e a mudanca preservar o requisito funcional.
