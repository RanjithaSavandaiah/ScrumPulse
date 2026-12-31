namespace ScrumPulse.Domain.Entities;

using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;

public class TeamLeave : BaseEntity
{
    public Guid TeamMemberId { get; set; }
    public TeamMember? TeamMember { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveCategory LeaveType { get; set; } = LeaveCategory.PrivilegeLeave;
    public LeaveSlotType LeaveSlot { get; set; } = LeaveSlotType.FullDay;
    public string Location { get; set; } = "Offshore";
    public bool IsApproved { get; set; } = true;

    public double TotalDays => CountDays();

    /// <param name="daysOff">Public holidays of the person. Nobody needs leave for those.</param>
    public double CountDays(IReadOnlySet<DateOnly>? daysOff = null)
    {
        if (LeaveSlot is LeaveSlotType.FirstHalf or LeaveSlotType.SecondHalf)
            return daysOff?.Contains(DateOnly.FromDateTime(StartDate)) == true ? 0 : 0.5;

        if (StartDate > EndDate) return 1.0;
        if (EndDate.Year - StartDate.Year > 2) return 1.0;

        // Leave at a weekend was entered on purpose, so it counts as one day.
        return WorkingHoursCalculator.CountWorkingDays(StartDate, EndDate) == 0
            ? 1
            : WorkingHoursCalculator.CountWorkingDays(StartDate, EndDate, daysOff);
    }

    /// <summary>Working days of this leave inside a period, such as a sprint.</summary>
    public double WorkingDaysWithin(DateTime periodStart, DateTime periodEnd, IReadOnlySet<DateOnly>? daysOff = null)
    {
        var from = StartDate.Date > periodStart.Date ? StartDate.Date : periodStart.Date;
        var to = EndDate.Date < periodEnd.Date ? EndDate.Date : periodEnd.Date;
        var workingDays = WorkingHoursCalculator.CountWorkingDays(from, to, daysOff);

        return LeaveSlot is LeaveSlotType.FirstHalf or LeaveSlotType.SecondHalf
            ? Math.Min(0.5, workingDays)
            : workingDays;
    }
}
