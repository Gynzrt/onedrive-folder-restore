using OneDriveFolderRestore.Core.Planning;

namespace OneDriveFolderRestore.Core.Execution;

/// <summary>Durable record of every action, written as it happens.</summary>
public interface IJournal : IDisposable
{
    string? Path { get; }

    void RunStarted(CopyPlan plan);

    void Record(CopyOutcome outcome);

    void RunFinished(ExecutionResult result);
}

public sealed class NullJournal : IJournal
{
    public string? Path => null;

    public void RunStarted(CopyPlan plan)
    {
    }

    public void Record(CopyOutcome outcome)
    {
    }

    public void RunFinished(ExecutionResult result)
    {
    }

    public void Dispose()
    {
    }
}
