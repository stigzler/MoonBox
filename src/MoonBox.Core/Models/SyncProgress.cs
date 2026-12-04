namespace MoonBox.Core.Models
{
    /// <summary>
    /// Reports the state of an application sync so a UI can show a status message and a progress bar.
    /// </summary>
    /// <param name="Message">What the sync is currently doing, in a form suitable for display.</param>
    /// <param name="Completed">How many applications have been handled so far.</param>
    /// <param name="Total">How many applications are being handled in total.</param>
    public sealed record SyncProgress(string Message, int Completed, int Total);
}
