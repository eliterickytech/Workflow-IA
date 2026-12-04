using System.Security.Cryptography;
using System.Text;

namespace PeopleBudget.Orchestrator.Shared.Git;

public static class MongoReviewFingerprint
{
  public static string Compute(string head, string branch, string index, string remote = "")
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
      $"mongo-review-v2\n{head.Trim()}\n{branch.Trim()}\n{remote.Trim()}\n{index}"))).ToLowerInvariant();
}
