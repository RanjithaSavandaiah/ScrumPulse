namespace ScrumPulse.Application.Sagas;

public interface ISagaStep<TContext>
{
    string StepName { get; }
    Task<bool> ExecuteAsync(TContext context, CancellationToken cancellationToken = default);
    Task CompensateAsync(TContext context, CancellationToken cancellationToken = default);
}

public interface ISagaOrchestrator<TContext, TResult>
{
    Task<SagaOutcome<TResult>> ExecuteAsync(TContext context, CancellationToken cancellationToken = default);
}

public closed record SagaOutcome<TResult>(IReadOnlyList<string> ExecutedSteps, IReadOnlyList<string> CompensatedSteps);

public sealed record SagaCompleted<TResult>(TResult Result, IReadOnlyList<string> ExecutedSteps)
    : SagaOutcome<TResult>(ExecutedSteps, []);

public sealed record SagaRolledBack<TResult>(string Reason, IReadOnlyList<string> ExecutedSteps, IReadOnlyList<string> CompensatedSteps)
    : SagaOutcome<TResult>(ExecutedSteps, CompensatedSteps);
