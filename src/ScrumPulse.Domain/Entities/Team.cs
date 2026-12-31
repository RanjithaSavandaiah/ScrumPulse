namespace ScrumPulse.Domain.Entities;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Domain.Common;

public class Team : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string JoinCode { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public string? DorChecklistJson { get; set; }
    public string? DodChecklistJson { get; set; }

    [ConcurrencyCheck]
    public int LastWorkItemNumber { get; set; }

    [ConcurrencyCheck]
    public int FailedPinAttempts { get; set; }

    public DateTime? PinLockedUntilUtc { get; set; }

    private const int PinAttemptsBeforeLock = 10;
    private static readonly TimeSpan FirstPinLock = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LongestPinLock = TimeSpan.FromHours(1);

    /// <summary>
    /// Counts an attempt at the PIN. False when locked. After a lock each attempt starts the next one, otherwise
    /// all 10,000 PINs could be tried in minutes.
    /// </summary>
    public bool TryStartPinAttempt(DateTime now)
    {
        if (PinLockedUntilUtc > now) return false;

        FailedPinAttempts++;
        if (FailedPinAttempts >= PinAttemptsBeforeLock)
        {
            var isFirstLock = FailedPinAttempts == PinAttemptsBeforeLock;
            PinLockedUntilUtc = now + (isFirstLock ? FirstPinLock : LongestPinLock);
        }

        return true;
    }

    public void ForgetPinAttempts()
    {
        FailedPinAttempts = 0;
        PinLockedUntilUtc = null;
    }
}
