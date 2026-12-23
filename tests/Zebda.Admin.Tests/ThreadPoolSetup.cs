using System.Runtime.CompilerServices;

namespace Zebda.Admin.Tests;

/// <summary>
/// Raises the minimum of thread pool workers before any test runs, as bUnit recommends. The test classes run in parallel
/// and some block a worker; above its minimum the pool adds threads only slowly. On a busy or small machine the renderer
/// then gets no thread in time, and <c>WaitForState</c>/<c>WaitForAssertion</c> fail although the component is right.
/// </summary>
internal static class ThreadPoolSetup
{
    /// <summary>The processor count alone is too low on small CI machines.</summary>
    private const int MinimumWorkers = 64;

    [ModuleInitializer]
    internal static void RaiseMinimumWorkers()
    {
        ThreadPool.GetMinThreads(out var workers, out var completionPorts);
        var raised = Math.Max(MinimumWorkers, Math.Max(workers, Environment.ProcessorCount * 4));
        if (!ThreadPool.SetMinThreads(raised, completionPorts))
        {
            throw new InvalidOperationException($"The thread pool refused a minimum of {raised} workers.");
        }
    }
}
