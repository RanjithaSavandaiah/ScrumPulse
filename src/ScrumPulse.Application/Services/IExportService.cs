namespace ScrumPulse.Application.Services;

public record ExportFileResult(byte[] Content, string ContentType, string FileName);

public interface IExportService
{
    Task<ExportFileResult?> ExportSprintCsvAsync(Guid sprintId, CancellationToken cancellationToken = default);

    /// <param name="includeOneToOneFeedback">Pass true only for a privileged session. Leaves the 1:1 records out otherwise.</param>
    Task<ExportFileResult> ExportJsonAsync(bool includeOneToOneFeedback = false, CancellationToken cancellationToken = default);
}
