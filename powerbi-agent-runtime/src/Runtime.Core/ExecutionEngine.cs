using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Core;

/// <summary>
/// Executes an ExecutionPlan by dispatching steps to the appropriate engines.
/// Step handlers are registered via <see cref="RegisterStepHandler"/>.
/// </summary>
public class ExecutionEngine : IExecutionEngine
{
    private readonly ISessionManager _sessionManager;
    private readonly Dictionary<string, Func<Session, ExecutionStep, Task<PatchSet?>>> _handlers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a new ExecutionEngine.</summary>
    public ExecutionEngine(ISessionManager sessionManager)
    {
        _sessionManager = sessionManager;
    }

    /// <summary>Registers a handler for a given step type (e.g., "createMeasure", "generatePage").</summary>
    public void RegisterStepHandler(string stepType, Func<Session, ExecutionStep, Task<PatchSet?>> handler)
    {
        _handlers[stepType] = handler;
    }

    /// <inheritdoc />
    public async Task<ExecutionResult> ExecuteAsync(string sessionId, ExecutionPlan plan)
    {
        var session = await _sessionManager.GetSessionAsync(sessionId);
        if (session == null)
        {
            return new ExecutionResult
            {
                Success = false,
                ErrorCode = "PBI-SESS-002",
                ErrorMessage = $"Session not found: {sessionId}"
            };
        }

        var result = new ExecutionResult { Success = true };

        foreach (var step in plan.Steps)
        {
            try
            {
                var patchSet = await ExecuteStepAsync(session, step);
                if (patchSet != null)
                {
                    result.PatchSets.Add(patchSet);
                }
            }
            catch (AgentException ex)
            {
                result.Success = false;
                result.ErrorCode = ex.ErrorCode;
                result.ErrorMessage = ex.Message;
                break;
            }
        }

        return result;
    }

    private Task<PatchSet?> ExecuteStepAsync(Session session, ExecutionStep step)
    {
        if (_handlers.TryGetValue(step.Type, out var handler))
        {
            return handler(session, step);
        }

        throw new AgentException("PBI-EXEC-001",
            $"No handler registered for step type: {step.Type}");
    }
}
