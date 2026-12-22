// Authors: Bent, with Claude Opus 5.5 (Anthropic)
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
        /// Gets the lyric services that a search can use.
        /// </summary>
        /// <param name="lyricsFinderData">The lyrics finder data.</param>
        /// <param name="failures">The failures during this automatic search of many items, or <c>null</c>.</param>
        /// <returns>The active services that have the settings they need and are not left out of the search.</returns>
        /// <exception cref="ArgumentNullException">lyricsFinderData</exception>
        public static List<AbstractLyricService> AvailableServices(LyricsFinderDataType lyricsFinderData, SearchFailures failures = null)
        {
            if (lyricsFinderData == null) throw new ArgumentNullException(nameof(lyricsFinderData));

            return lyricsFinderData.ActiveLyricServices
                .Where(s => (s.MissingSettingText == null) && !(failures?.IsLeftOut(s) ?? false))
                .ToList();
        }


        /// <summary>
        /// Gets the message that tells why no lyric service can be used, if so; checked before every search, manual and
        /// "Search all", so that no search starts without a service to ask.
        /// </summary>
        /// <param name="lyricsFinderData">The lyrics finder data.</param>
        /// <returns>
        /// <c>null</c> if at least one service can be used; otherwise the message: no service is active, or each active
        /// service with what it lacks or why it is suspended, and what to do.
        /// </returns>
        /// <exception cref="ArgumentNullException">lyricsFinderData</exception>
        public static string UnusableServicesText(LyricsFinderDataType lyricsFinderData)
        {
            if (lyricsFinderData == null) throw new ArgumentNullException(nameof(lyricsFinderData));

            if (AvailableServices(lyricsFinderData).Count > 0)
                return null;

            // ActiveLyricServices leaves the suspended services out, so they are found here
            var active = lyricsFinderData.LyricServices.Where(s => s.IsImplemented && s.IsActive).ToList();

            var head = (active.Count == 0)
                ? "No lyric service is active."
                : "None of the active lyric services can be used:" + Constants.DoubleNewLine
                    + string.Join(Constants.NewLine, active.Select(s => $"- {s.Credit.ServiceName}: "
                        + (s.IsSuspended ? $"suspended for this session: {s.SuspendedReason}" : s.MissingSettingText)));

            return head + Constants.DoubleNewLine
                + "Activate a service or enter what is missing in Tools > Lyric Services." + Constants.NewLine
                + "The search is not started.";
        }


        /// <summary>
        /// Gets the result for an item from the results of the services that were asked.
        /// </summary>
        /// <param name="services">The service clones from <see cref="SearchAsync"/>.</param>
        /// <param name="isCanceled">if set to <c>true</c> the user has stopped the search.</param>
        /// <returns>
        /// <c>Found</c> if any service found a lyric; else <c>Canceled</c> if the search was stopped; else <c>NotFound</c> if any
        /// service answered; else <c>Error</c>, as nobody has looked for the lyric; <c>NotProcessedYet</c> if no service was asked.
        /// </returns>
        /// <exception cref="ArgumentNullException">services</exception>
        public static LyricsResultEnum ItemResult(IEnumerable<AbstractLyricService> services, bool isCanceled)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));

            var results = services.Select(s => s.LyricResult).ToList();

            return results.Contains(LyricsResultEnum.Found) ? LyricsResultEnum.Found
                : isCanceled ? LyricsResultEnum.Canceled
                : results.Contains(LyricsResultEnum.NotFound) ? LyricsResultEnum.NotFound
                : (results.Count > 0) ? LyricsResultEnum.Error
                : LyricsResultEnum.NotProcessedYet;
        }


        /// <summary>
        /// Searches for lyrics in all available lyric services.
        /// </summary>
        /// <param name="lyricsFinderData">The lyrics finder data.</param>
        /// <param name="mcItem">The Media Center item.</param>
        /// <param name="exceptions">The exceptions.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all the lyrics from all the services; else stop at the first lyric found.</param>
        /// <param name="failures">The failures during this automatic search of many items; <c>null</c> for a single search.</param>
        /// <param name="pageProgress">Receives the lyric page each service is fetching, see <see cref="AbstractLyricService.PageProgress"/>; <c>null</c> for none.</param>
        /// <returns>
        /// List of service clones.
        /// </returns>
        /// <exception cref="ArgumentNullException">lyricsFinderData
        /// or
        /// mcItem</exception>
        /// <exception cref="Exception">Error cloning service {service.Credit.ServiceName}.</exception>
        /// <remarks>
        /// <para>We clone each service before using the clone to the search.</para>
        /// <para>This is done in order to avoid duplicate lyrics during concurrent searches with the same service.</para>
        /// <para>Afterwards the clones' counters are added to the services in <paramref name="lyricsFinderData"/>, which is then
        /// saved. A service that disabled itself is suspended for the rest of the session instead of being disabled, see
        /// <see cref="AbstractLyricService.SuspendedReason"/>.</para>
        /// <para>With <see cref="MainDataType.SerialServiceRequestsDuringAutomaticSearch"/> the services are called one at a
        /// time until one finds a lyric; else they are called at the same time, and the requests still running are canceled
        /// when one finds a lyric.</para>
        /// <para>A failing service does not stop the search and does not throw: its exceptions are added to
        /// <paramref name="exceptions"/>, the same way whether the services were called serially or in parallel. A service
        /// that is canceled because another one found a lyric has not failed.</para>
        /// </remarks>
        public static async Task<List<AbstractLyricService>> SearchAsync(LyricsFinderDataType lyricsFinderData, McMplItem mcItem, IList<Exception> exceptions, CancellationToken cancellationToken, bool isGetAll = false, SearchFailures failures = null, IProgress<LyricPageProgress> pageProgress = null)
        {
            var ret = new List<AbstractLyricService>(); // List of service clones
            var services = new List<AbstractLyricService>(); // List of services in LyricsFinderData
            var tasks = new List<Task<AbstractLyricService>>(); // One search task per service clone
            var abandonedTasks = new List<Task<AbstractLyricService>>(); // Still running when another service found a lyric

            // The arguments are checked before the try, because the finally block below uses them.
            if (lyricsFinderData == null) throw new ArgumentNullException(nameof(lyricsFinderData));
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));
            if (exceptions is null) throw new ArgumentNullException(nameof(exceptions));

            using (var searchSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                async Task<Task<AbstractLyricService>> StartAsync(AbstractLyricService service)
                {
                    var serviceClone = service.Clone() as AbstractLyricService ?? throw new Exception($"Error cloning service {service.Credit.ServiceName}.");

                    // The clone's totals count this search only, and are added to the original service afterwards.
                    // Reset before the search starts, or a fast first request could be counted and then reset away.
                    // The ...Today counters are kept on purpose: a quota check in the clone counts on them.
                    await serviceClone.ResetTotalCountersAsync();

                    serviceClone.PageProgress = pageProgress;

                    var task = serviceClone.ProcessAsyncWrapper(mcItem, searchSource.Token, isGetAll);

                    services.Add(service);
                    ret.Add(serviceClone);
                    tasks.Add(task);

                    return task;
                }

                try
                {
                    var isSerial = !isGetAll && lyricsFinderData.MainData.SerialServiceRequestsDuringAutomaticSearch;

                    foreach (var service in AvailableServices(lyricsFinderData, failures))
                    {
                        if (cancellationToken.IsCancellationRequested)
                            break;

                        var task = await StartAsync(service);

                        if (isSerial)
                        {
                            await WhenAllEndedAsync(new[] { task });

                            if ((task.Status == TaskStatus.RanToCompletion) && (task.Result.LyricResult == LyricsResultEnum.Found))
                                break;
                        }
                    }

                    if (!isGetAll && !isSerial)
                    {
                        _ = await tasks.WhenAny(t => t.Result.LyricResult == LyricsResultEnum.Found);

                        // Either a lyric is found, or all the tasks have ended
                        abandonedTasks.AddRange(tasks.Where(t => !t.IsCompleted));
                        searchSource.Cancel();
                    }
                }
                finally
                {
                    // Nothing may run on after the return: the counters below would miss it, and it uses the token source.
                    await WhenAllEndedAsync(tasks);
                    _ = tasks.Except(abandonedTasks).CollectExceptions(exceptions);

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

                            SetResult(service, serviceClone, tasks[i], abandonedTasks.Contains(tasks[i]), failures);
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
            }

            return ret;
        }


        /// <summary>
        /// Sets the result of a search clone that did not complete, and adds the outcome to the failures.
        /// </summary>
        /// <param name="service">The service.</param>
        /// <param name="serviceClone">The search clone of the service.</param>
        /// <param name="task">The search task of the clone.</param>
        /// <param name="isAbandoned">if set to <c>true</c> the task was canceled because another service found a lyric.</param>
        /// <param name="failures">The failures, or <c>null</c>.</param>
        private static void SetResult(AbstractLyricService service, AbstractLyricService serviceClone, Task<AbstractLyricService> task, bool isAbandoned, SearchFailures failures)
        {
            if (task.Status == TaskStatus.RanToCompletion)
            {
                failures?.AddAnswer(service);
                return;
            }

            var isFailure = task.IsFaulted && !isAbandoned;

            if (isFailure)
                failures?.AddFailure(service, task.Exception.Flatten().InnerException.InnermostMessage());

            // A manual search may have found some lyrics before it failed
            if (serviceClone.LyricResult != LyricsResultEnum.Found)
                serviceClone.LyricResult = isFailure ? LyricsResultEnum.Error : LyricsResultEnum.Canceled;
        }


        /// <summary>
        /// Gets the message of the innermost exception, which is the actual cause.
        /// </summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The message.</returns>
        private static string InnermostMessage(this Exception exception)
        {
            return (exception.InnerExceptionChain().LastOrDefault() ?? exception).Message.Trim();
        }


        /// <summary>
        /// Waits until all the tasks have ended, without throwing their exceptions.
        /// </summary>
        /// <param name="tasks">The tasks.</param>
        private static async Task WhenAllEndedAsync(IEnumerable<Task> tasks)
        {
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception)
            {
                // The failures are collected from the tasks themselves.
            }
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
