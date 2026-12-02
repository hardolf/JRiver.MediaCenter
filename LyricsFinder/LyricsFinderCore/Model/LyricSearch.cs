using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model
{

    /// <summary>
    /// Lyric search type.
    /// </summary>
    [ComVisible(false)]
    public static class LyricSearch
    {

        // Instantiate a Singleton of the Semaphore with a value of 1. 
        // This means that only 1 thread can be granted access at a time. 
        // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
        private static readonly SemaphoreSlim _semaphoreSlim = new SemaphoreSlim(1, 1);

        /// <summary>
        /// Searches for lyrics in all lyric services.
        /// </summary>
        /// <param name="lyricsFinderData">The lyrics finder data.</param>
        /// <param name="mcItem">The Media Center item.</param>
        /// <param name="exceptions">The exceptions.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> [get all].</param>
        /// <returns>
        /// Listof service clones.
        /// </returns>
        /// <exception cref="ArgumentNullException">lyricsFinderData
        /// or
        /// mcItem</exception>
        /// <exception cref="Exception">Error cloning service {service.Credit.ServiceName}.</exception>
        /// <remarks>
        /// <para>We clone each active service before using the clone to the search.</para>
        /// <para>This is done in order to avoid duplicate lyrics during concurrent searches with the same service.</para>
        /// <para>Afterwards the clones' counters are added to the services in <paramref name="lyricsFinderData"/>, which is then
        /// saved. A service that disabled itself is suspended for the rest of the session instead of being disabled, see
        /// <see cref="AbstractLyricService.SuspendedReason"/>.</para>
        /// <para>A failing service does not stop the search and does not throw: its exceptions are added to
        /// <paramref name="exceptions"/>, the same way whether the services were called serially or in parallel.
        /// Only the tasks that have completed when the search returns are inspected, so a service that is still
        /// running when another one finds a lyric may fail unnoticed.</para>
        /// </remarks>
        public static async Task<List<AbstractLyricService>> SearchAsync(LyricsFinderDataType lyricsFinderData, McMplItem mcItem, IList<Exception> exceptions, CancellationToken cancellationToken, bool isGetAll = false)
        {
            var ret = new List<AbstractLyricService>(); // List of service clones
            var services = new List<AbstractLyricService>(); // List of services in LyricsFinderData
            var tasks = new List<Task<AbstractLyricService>>(); // One search task per service clone

            // The arguments are checked before the try, because the finally block below uses them.
            if (lyricsFinderData == null) throw new ArgumentNullException(nameof(lyricsFinderData));
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));
            if (exceptions is null) throw new ArgumentNullException(nameof(exceptions));

            try
            {
                // Set up the tasks for the search
                foreach (var service in lyricsFinderData.ActiveLyricServices)
                {
                    var serviceClone = service.Clone() as AbstractLyricService ?? throw new Exception($"Error cloning service {service.Credit.ServiceName}.");

                    // The clone's totals count this search only, and are added to the original service afterwards.
                    // Reset before the search starts, or a fast first request could be counted and then reset away.
                    // The ...Today counters are kept on purpose: a quota check in the clone counts on them.
                    await serviceClone.ResetTotalCountersAsync();

                    var task = serviceClone.ProcessAsyncWrapper(mcItem, cancellationToken, isGetAll);

                    services.Add(service);
                    ret.Add(serviceClone);
                    tasks.Add(task);
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    if (isGetAll)
                        try
                        {
                            _ = await Task.WhenAll(tasks);
                        }
                        catch (Exception)
                        {
                            // Every failure is collected from the tasks themselves in the finally block below.
                        }
                    else
                    {
                        if (lyricsFinderData.MainData.SerialServiceRequestsDuringAutomaticSearch)
                        {
                            foreach (var task in tasks)
                            {
                                AbstractLyricService result = null;

                                try
                                {
                                    result = await task;
                                }
                                catch (Exception)
                                {
                                    // Collected in the finally block below, exactly as in the parallel path.
                                }

                                if (cancellationToken.IsCancellationRequested)
                                    break;

                                if (result?.LyricResult == LyricsResultEnum.Found)
                                    break;
                            }
                        }
                        else
                            _ = await tasks.WhenAny(t => t.Result.LyricResult == LyricsResultEnum.Found);
                    }
                }
            }
            finally
            {
                // Collect the failures of every completed task, so that a failing service is reported the same
                // way whether the search ran serially or in parallel.
                _ = tasks.CollectExceptions(exceptions);

                // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
                await _semaphoreSlim.WaitAsync();

                try
                {
                    // Add the clone counters back to the original services, and suspend the services that disabled
                    // themselves. A suspension is not saved, so such a service is active again after a restart.
                    // The user's own IsActive choice is left alone; a service the user disabled meanwhile stays disabled.
                    for (int i = 0; i < services.Count; i++)
                    {
                        var service = services[i];
                        var serviceClone = ret[i];

                        await service.IncrementRequestCountersAsync(serviceClone.RequestCountTotal);
                        await service.IncrementHitCountersAsync(serviceClone.HitCountTotal);

                        if (!serviceClone.IsActive && service.IsActive && !service.IsSuspended)
                            service.SuspendedReason = SuspensionReason(tasks[i]);
                    }

                }
                finally
                {
                    // Save the service counters in the live data, which is the instance the counters were added to
                    try
                    {
                        await lyricsFinderData.SaveAsync();
                    }
                    finally
                    {
                        _semaphoreSlim.Release();
                    }
                }
            }

            return ret;
        }


        /// <summary>
        /// Gets the reason to show for a service that disabled itself during the search.
        /// </summary>
        /// <param name="task">The search task of the service clone.</param>
        /// <returns>The message of the error that made the service disable itself, or a generic text.</returns>
        /// <remarks>
        /// The services wrap their errors in a "process failed for ..." exception, so the innermost lyric service
        /// exception in the chain is used: that is the one telling why, e.g. a quota or a bot protection block.
        /// </remarks>
        private static string SuspensionReason(Task<AbstractLyricService> task)
        {
            var error = (task?.IsFaulted ?? false)
                ? task.Exception?.InnerException
                : null;
            var cause = (error == null)
                ? null
                : new[] { error }.Concat(error.InnerExceptionChain()).OfType<LyricServiceBaseException>().LastOrDefault() ?? error;
            var ret = cause?.Message?.Trim();

            return ret.IsNullOrEmptyTrimmed()
                ? "The service suspended itself after an error."
                : ret;
        }

    }

}
