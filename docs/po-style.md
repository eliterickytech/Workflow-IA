# Base PO Style do Portal

O Portal usa `@po-ui/style` 21.35.0, com versao fixa no package-lock, como fonte dos
tokens de cores e tipografia. Referencia: https://github.com/po-ui/po-style.
A aplicacao continua em React.

`src/frontend/src/main.tsx` importa as variaveis oficiais uma vez. A ponte em
`src/frontend/src/styles/po-theme.css` conecta esses tokens aos componentes e aos
nomes semanticos existentes (`--card-bg`, `--fg1`, `--border`). A camada React
controla o markup e o comportamento; o CSS completo dos componentes Angular nao
e carregado. Assim, o tema nao depende da estrutura interna de outro framework.

## Componentes compartilhados

Importar de `src/frontend/src/components/po/index.ts`:

| Componente | Uso |
| --- | --- |
| PoGrid | Layout responsivo, largura minima de coluna e espacamento |
| PoKpiGrid | Grade responsiva para indicadores |
| PoKpi / PoKpiCard | Indicador com icone obrigatorio; aceita conteudo e graficos |
| PoTable | Tabela existente com ordenacao, filtro e configuracao de colunas |
| PoCombo | Seletor com label, ajuda, erro, pesquisa e teclado |
| PoTextField / PoTextareaField | Campos com IDs unicos, label e mensagens associadas |
| PoText | Variantes tipograficas e cores semanticas de texto |

`Widgets.tsx` reexporta PoKpi como StatCard e PoKpiCard como KpiCard. As telas
existentes usam a mesma implementacao, sem manter uma segunda versao do indicador.
PoCombo reaproveita PoSelect. PoTable permanece a fonte unica da tabela, inclusive
para tabelas com cabecalhos agrupados que nao admitem reordenacao automatica.

Exemplo de formulario:

```tsx
<PoGrid minColumnWidth={240}>
  <PoTextField label="Nome" value={name} onChange={onNameChange} required />
  <PoCombo label="Ambiente" value={environment} onChange={onEnvironmentChange}>
    <option value="dev">Desenvolvimento</option>
    <option value="prod">Producao</option>
  </PoCombo>
</PoGrid>
```

Adocao inicial: indicadores das visoes executiva e operacional do Painel,
formulario de projetos, custo-hora do ROI e horas/dias por ponto de estimativa.
Tabelas e controles existentes recebem o estilo pela camada compartilhada.

## Configuracao de aparencia

O painel de personalizacao usa a lista central PRIMARY_PRESETS de useTweaks.
A cor escolhida alimenta `--color-brand-01-base` e os tokens de acao. Claro/escuro
preservam suas superficies e contraste. Densidades compact, regular e comfy
aplicam alturas de campo de 36, 44 e 48 pixels e espacamento correspondente.
O tema e aplicado no escopo da aplicacao, inclusive nos popovers dos combos.

## Validacao

- Suite do frontend: 165 testes aprovados, incluindo quatro testes dos novos campos.
- Build de producao aprovado; avisos existentes de anotacoes SignalR e chunks grandes.
- Quatro cenarios em Chrome isolado: claro/escuro, desktop de 1440 pixels e celular
  de 390 pixels. Tres densidades exercitadas.
- Selecao de combo por teclado, alteracao de cor/tema/densidade e ausencia de
  overflow horizontal do formulario conferidas. Sem erros JavaScript de pagina.
- Respostas da API e negociacao do hub foram interceptadas com fixtures. Nenhum
  cadastro foi salvo. As capturas nao comprovam integracao com backend.

Capturas: [desktop escuro](assets/po-style/projects-dark.png),
[formulario claro](assets/po-style/form-light.png),
[formulario no celular](assets/po-style/form-mobile-light.png).
Medidas: [report.json](assets/po-style/report.json).

Na pasta `src/frontend`: `npm test` e `npm run build`.
Para repetir as capturas, manter o Portal local na porta 5173 e executar
`node scripts/validate-po-style.mjs` com Playwright disponivel e Chrome instalado.
O primeiro argumento opcional aceita o caminho de um modulo Playwright instalado
fora do projeto; o segundo permite mudar a URL local. O script recusa hosts remotos.
