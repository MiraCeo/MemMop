using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MemMop.Core.Reclaimers;

/// <summary>
/// Trims every process's working set. The pages are not freed - they return to standby or the page file -
/// and programs that need them again will fault them back in, which is why this is the option that users
/// can actually feel.
/// </summary>
public sealed class WorkingSetReclaimer : IMemoryReclaimer
{
    private readonly Func<IReadOnlyCollection<string>> _excluded;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkingSetReclaimer"/> class.
    /// </summary>
    /// <param name="excluded">
    /// Reads the process names to leave alone; comparison ignores case. It is asked for the names on every
    /// run rather than handed a list, because the whitelist can be edited while the program is running and a
    /// list captured here would quietly stop matching the page the user is looking at.
    /// </param>
    public WorkingSetReclaimer(Func<IReadOnlyCollection<string>>? excluded = null)
    {
        _excluded = excluded ?? (() => Array.Empty<string>());
    }

    /// <inheritdoc/>
    public string Name => "WorkingSet";

    /// <summary>
    /// Gets the names this reclaimer would skip right now. Only the tests read it; the trimmer asks the same
    /// source on every run, which is what keeps the whitelist page and the trimmer talking about one list.
    /// </summary>
    internal IReadOnlyCollection<string> ExcludedNow => _excluded();

    /// <summary>
    /// Decides whether one process is on the list. The comparison ignores case, because Windows reports a
    /// name in whatever case the executable happened to use, and it matches the whole name: no ".exe" is
    /// stripped and no prefix is accepted, since either would start matching names the user never typed.
    /// </summary>
    /// <param name="processName">The name Windows reports.</param>
    /// <param name="excluded">The names to leave alone.</param>
    /// <returns><c>true</c> when the process must be left alone.</returns>
    internal static bool IsExcluded(string processName, IReadOnlyCollection<string> excluded) =>
        excluded.Contains(processName, StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public ReclaimResult Reclaim()
    {
        if (!Privileges.TryEnable(NativeMethods.SeDebugPrivilege, out var privilegeError))
            return ReclaimResult.Failure(privilegeError);

        var before = MemorySnapshot.Capture().Available;
        var failures = 0;
        var excluded = _excluded();

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (IsExcluded(process.ProcessName, excluded))
                    continue;

                if (!NativeMethods.EmptyWorkingSet(process.Handle))
                    failures++;
            }
            catch (Exception)
            {
                // protected processes refuse the handle; that is expected, not an error to surface
                failures++;
            }
            finally
            {
                process.Dispose();
            }
        }

        var freed = MemorySnapshot.Capture().Available - before;

        // a handful of failures is normal on a desktop; report only when nothing could be trimmed
        return failures > 0 && failures >= before / 1024
            ? ReclaimResult.Failure($"{failures} process(es) could not be trimmed")
            : new ReclaimResult(true, freed, null);
    }
}
