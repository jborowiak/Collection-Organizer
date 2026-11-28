namespace SugarBags.Worker;

public sealed class IndexingOptions
{
    /// <summary>Off, photos stay queued.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Attempts before a photo is given up.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Wait before the second attempt; doubled before each further one.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How long a message is hidden while its photo is being indexed. After a crash the photo is
    /// tried again when this has passed.
    /// </summary>
    public TimeSpan ProcessingTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How often an empty queue is looked at: quickly right after work, then more and more rarely
    /// up to <see cref="MaxPollDelay"/>.
    /// </summary>
    public TimeSpan MinPollDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan MaxPollDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>The wait after the given failed attempt (1 for the first).</summary>
    public TimeSpan DelayAfter(long attempt)
    {
        var factor = Math.Pow(2, Math.Clamp(attempt - 1, 0, 30));
        return TimeSpan.FromTicks((long)Math.Min(RetryDelay.Ticks * factor, MaxRetryDelay.Ticks));
    }

    public void Validate()
    {
        if (MaxAttempts < 1 || RetryDelay < TimeSpan.Zero || MaxRetryDelay < RetryDelay
            || ProcessingTimeout < TimeSpan.FromSeconds(1)
            || MinPollDelay <= TimeSpan.Zero || MaxPollDelay < MinPollDelay)
        {
            throw new InvalidOperationException("The indexing options are inconsistent.");
        }
    }
}
