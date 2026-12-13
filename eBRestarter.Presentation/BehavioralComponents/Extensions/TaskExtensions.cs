using Microsoft.Extensions.Logging;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

public static class TaskExtensions
{

    public static void Forget(this Task task, ILogger logger, string context)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(logger);

        if (task.IsCompleted)
        {
            if (task.IsFaulted && task.Exception is not null)
            {
                LogFault(task.Exception);
            }
            return;
        }

        task.ContinueWith(
            static (completedTask, state) =>
            {
                (ILogger? logger, string? operationContext) = ((ILogger, string))state!;
                if (completedTask.Exception is not null)
                {
                    logger.LogFireAndForgetTaskFaulted(completedTask.Exception.Flatten(), operationContext);
                }
            },
            (logger, context),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        void LogFault(AggregateException exception)
        {
            logger.LogFireAndForgetTaskFaulted(exception.Flatten(), context);
        }
    }
}
