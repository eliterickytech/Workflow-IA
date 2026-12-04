namespace PeopleBudget.Orchestrator.RAG.Configuration;

/// <summary>
/// Post-merge ranking settings for knowledge retrieval. Category boosts multiply the
/// merged score by document category (rag_folder_sources categories), replacing the
/// previously hardcoded authority multipliers with configuration (RIC-46).
/// </summary>
public class RagRankingSettings
{
  public const string SectionName = "KnowledgeRanking";

  /// <summary>
  /// Score multiplier per document category. Categories absent from the map use 1.0.
  /// </summary>
  /// <summary>
  /// Whether the candidate pool is reordered by the model before it reaches the caller.
  /// Off keeps the pure retrieval order, which is the comparison baseline.
  /// </summary>
  public bool RerankEnabled { get; set; } = true;

  /// <summary>
  /// How many candidates the rerank sees. Measured on the golden set (31 questions, TopK 10),
  /// sweeping 10/20/30/50:
  ///
  /// <code>
  /// pool   Hit@1        Hit@3   Hit@5   MRR     prompt
  ///   10   9  (29,0%)     20      24    0,484   no rerank
  ///   20   15 (48,4%)     19      24    0,584   ~2.150 tokens
  ///   30   15 (48,4%)     20      24    0,592   ~3.225 tokens
  ///   50   15 (48,4%)     20      25    0,593   ~5.375 tokens
  /// </code>
  ///
  /// <para>Two readings decide the value. The curve flattens at 20 — Hit@1 is identical across
  /// 20, 30 and 50, and MRR moves 0,009 over that whole range while two runs of the SAME pool
  /// differ by 0,004. And <b>50 buys nothing</b>: +0,001 MRR for 67% more prompt, which is
  /// noise paid for in latency. Above 30 is waste, and that is the useful half of this
  /// measurement.</para>
  ///
  /// <para>30 stays because 20 loses a little on MRR and Hit@3 in every reading; the gap is
  /// small, so a deployment under latency pressure can drop to 20 and keep the whole Hit@1
  /// gain, which is where the rerank actually pays.</para>
  /// </summary>
  public int RerankCandidatePool { get; set; } = 30;

  public Dictionary<string, double> CategoryBoosts { get; set; } = new(StringComparer.OrdinalIgnoreCase)
  {
    ["business_rules"] = 1.30,
    ["activity-outputs"] = 1.20,
    ["project_instructions"] = 1.10,
    ["agent_instructions"] = 1.10,
    ["general_docs"] = 1.00,
    ["ai_config"] = 1.00
  };
}
