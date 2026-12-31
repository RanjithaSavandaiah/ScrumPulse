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

    public double TotalDays
    {
        get
        {
            if (LeaveSlot == LeaveSlotType.FirstHalf || LeaveSlot == LeaveSlotType.SecondHalf)
                return 0.5;

            if (StartDate > EndDate) return 1.0;
            if (EndDate.Year - StartDate.Year > 2) return 1.0;

            int businessDays = 0;
            var currentDay = StartDate.Date;
            var end = EndDate.Date;
            while (currentDay <= end && businessDays < 365)
            {
                if (currentDay.DayOfWeek != DayOfWeek.Saturday && currentDay.DayOfWeek != DayOfWeek.Sunday)
                {
                    businessDays++;
                }
                currentDay = currentDay.AddDays(1);
            }
            return Math.Max(1, businessDays);
        }
    }

    /// <summary>Working days of this leave inside a period, such as a sprint.</summary>
    public double WorkingDaysWithin(DateTime periodStart, DateTime periodEnd)
    {
        var from = StartDate.Date > periodStart.Date ? StartDate.Date : periodStart.Date;
        var to = EndDate.Date < periodEnd.Date ? EndDate.Date : periodEnd.Date;
        var workingDays = WorkingHoursCalculator.CountWorkingDays(from, to);

        return LeaveSlot is LeaveSlotType.FirstHalf or LeaveSlotType.SecondHalf
            ? Math.Min(0.5, workingDays)
            : workingDays;
    }
}
