namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Finds the repository root by walking up from the executable location until
/// the orchestrator solution file is found.
/// </summary>
internal static class RepositoryLocator
{
    private const string SolutionFileName = "PeopleBudget.Orchestrator.sln";

    /// <summary>
    /// Resolves the repository root, or null when the solution cannot be found.
    /// </summary>
    /// <param name="explicitRoot">Optional root supplied on the command line.</param>
    public static string? Resolve(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            return File.Exists(Path.Combine(explicitRoot, SolutionFileName)) ? Path.GetFullPath(explicitRoot) : null;
        }

        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, SolutionFileName)))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, SolutionFileName)))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return null;
    }
}
