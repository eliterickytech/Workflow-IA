using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Tetos de gasto de uma execucao de workflow (RIC-233).
///
/// <para>Motivo: em 09/08/2026 uma unica execucao consumiu 13.265.663 tokens e US$ 14,32 em
/// 173 voltas, e nada no caminho poderia te-la interrompido.</para>
///
/// <para>As camadas, e a distincao importa:</para>
/// <list type="bullet">
///   <item><see cref="MaxExecutionCostUsd"/> e <see cref="MaxExecutionTokens"/> vivem no
///   ORQUESTRADOR, sao conferidos entre steps e valem para as QUATRO CLIs — nao dependem de a
///   ferramenta oferecer limite proprio.</item>
///   <item>O que RESTA do teto em dolar vira <c>--max-budget-usd</c> da invocacao (RIC-257),
///   limitando o step em curso. So o <c>claude</c> aceita hoje.</item>
/// </list>
///
/// <para>Ate a RIC-271 existia tambem um <c>MaxStepCostUsd</c>, documentado como "repassado a
/// CLI". Nao era lido em lugar nenhum: o repasse sempre foi feito com o saldo do teto da
/// execucao. Saiu para nao ensinar que existia um teto por step que ninguem aplicava.</para>
/// </summary>
public sealed class ExecutionBudgetOptions
{
  public const string SectionName = "ExecutionBudget";

  /// <summary>
  /// Teto do acumulado de UMA execucao, em dolares. Ao ser alcancado, o proximo step nao
  /// chega a ser invocado.
  ///
  /// <para>Padrao 25: a execucao que motivou esta guarda custou US$ 14,32, entao 25 deixa
  /// folga para uma atividade grande e ainda interrompe a que disparou. Zero desliga — nao e
  /// "teto de zero dolar", que impediria qualquer trabalho.</para>
  /// </summary>
  public decimal MaxExecutionCostUsd { get; set; } = 25m;

  /// <summary>
  /// Teto do acumulado de UMA execucao, em tokens (RIC-271). Conferido no mesmo ponto que o
  /// teto em dolar; o que estourar primeiro interrompe.
  ///
  /// <para>Existe porque a execucao roda pelas CLIs em assinatura de valor fixo: ali o dolar
  /// e uma conta de referencia, e o que acaba de verdade e a cota da assinatura, que se mede
  /// em token. E quando a CLI nao reporta uso, o dolar vem de uma estimativa por tabela, enquanto
  /// o token vem da medicao ou da estimativa por tamanho — o mais proximo do real que existe.</para>
  ///
  /// <para>Padrao ZERO (desligado) de proposito: um teto em token precisa sair da distribuicao
  /// real de consumo por execucao, que o painel tem e este codigo nao. Escolher um numero aqui
  /// sem esse dado seria trocar um incidente de custo por um de execucao interrompida sem
  /// motivo. Configure em <c>ExecutionBudget:MaxExecutionTokens</c>.</para>
  /// </summary>
  public int MaxExecutionTokens { get; set; }
}
