namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;

/// <param name="Location">Empty when everybody has the day off.</param>
public record PublicHolidayDto(Guid Id, DateOnly Date, string Name, string Location);

public record HolidayEntry(DateOnly Date, [Required, StringLength(100)] string Name);

/// <param name="Location">Empty for everybody, otherwise the location as it is written at the members.</param>
public record AddHolidaysRequest(
    [Required, Length(1, 100)] IReadOnlyList<HolidayEntry> Days,
    [StringLength(50)] string? Location = null);
