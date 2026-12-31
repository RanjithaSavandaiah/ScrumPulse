namespace ScrumPulse.Application.DTOs;

using System.ComponentModel.DataAnnotations;
using ScrumPulse.Application.Common.Validation;

public record TechTalkLogDto(
    Guid Id,
    string Topic,
    Guid PresenterId,
    string? PresenterName,
    DateTime TalkDate,
    int DurationMinutes,
    string? KeyTakeaways,
    string? SlidesUrl
);

public record CreateTechTalkRequest(
    [Required][StringLength(250, MinimumLength = 3)] string Topic,
    [Required] Guid PresenterId,
    DateTime? TalkDate = null,
    [Range(5, 480)] int DurationMinutes = 30,
    [StringLength(2000)] string? KeyTakeaways = null,
    [StringLength(500)][WebLink] string? SlidesUrl = null
);

public record UpdateTechTalkRequest(
    [Required][StringLength(250, MinimumLength = 3)] string Topic,
    [Required] Guid PresenterId,
    DateTime TalkDate,
    [Range(5, 480)] int DurationMinutes,
    [StringLength(2000)] string? KeyTakeaways = null,
    [StringLength(500)][WebLink] string? SlidesUrl = null
);
