namespace ScrumPulse.Api.Controllers;

using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ScrumPulse.Api.Filters;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Integration;
using ScrumPulse.Application.Services;

/// <summary>Board connection of the squad, and the imports. The token is never returned.</summary>
[Route("api/board-connections")]
[RequireScrumMaster]
public sealed class BoardConnectionsController(
    IBoardConnectionService boardConnectionService,
    ILogger<BoardConnectionsController> logger) : BaseApiController
{
    // Also on the endpoint, so Kestrel rejects large files early.
    private const int MaxImportUploadBytes = 8 * 1024 * 1024;

    /// <summary>Returns the squad's connection, or 204 when none is configured.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(BoardConnectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult<BoardConnectionDto>> GetConnection(CancellationToken cancellationToken = default)
    {
        var connection = await boardConnectionService.GetConnectionAsync(cancellationToken);

        return connection is null ? NoContent() : Ok(connection);
    }

    [HttpGet("state-mapping-defaults")]
    [ProducesResponseType(typeof(BoardStateMappingDefaultsDto), StatusCodes.Status200OK)]
    public ActionResult<BoardStateMappingDefaultsDto> GetStateMappingDefaults() =>
        Ok(new BoardStateMappingDefaultsDto(BoardStateMapping.AzureDevOpsDefaults));

    [HttpPut]
    [ProducesResponseType(typeof(BoardConnectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BoardConnectionDto>> SaveConnection(
        [FromBody] SaveBoardConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!IsSupportedOrganizationUrl(request.OrganizationUrl))
        {
            ModelState.AddModelError(
                nameof(request.OrganizationUrl),
                "Enter the HTTPS URL of an Azure DevOps organisation, for example https://dev.azure.com/contoso.");

            return ValidationProblem(ModelState);
        }

        var connection = await boardConnectionService.SaveConnectionAsync(request, cancellationToken);

        return Ok(connection);
    }

    /// <summary>Also deletes the token.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteConnection(CancellationToken cancellationToken = default) =>
        await boardConnectionService.DeleteConnectionAsync(cancellationToken) ? NoContent() : NotFound();

    [HttpPost("test")]
    [EnableRateLimiting("ai")]
    [ProducesResponseType(typeof(BoardConnectionTestResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<BoardConnectionTestResult>> TestConnection(CancellationToken cancellationToken = default) =>
        Ok(await boardConnectionService.TestConnectionAsync(cancellationToken));

    /// <summary>Rate limited, because a sync sends many requests to somebody else's Azure DevOps.</summary>
    [HttpPost("sync")]
    [EnableRateLimiting("ai")]
    [ProducesResponseType(typeof(BoardSyncResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BoardSyncResultDto>> Sync(
        [FromQuery] bool fullResync = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await boardConnectionService.SyncAsync(fullResync, cancellationToken);

            return Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "No board connected",
                Detail = exception.Message
            });
        }
    }

    /// <summary>For squads whose client does not hand out tokens.</summary>
    [HttpPost("import")]
    [RequestSizeLimit(MaxImportUploadBytes)]
    [ProducesResponseType(typeof(BoardSyncResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BoardSyncResultDto>> ImportFile(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "No file received",
                Detail = "Choose the CSV exported from your Azure DevOps query."
            });
        }

        if (!HasCsvExtension(file.FileName))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Unsupported file type",
                Detail =
                    "Only a .csv export is supported. In Azure DevOps open your query, then " +
                    "choose Export to CSV."
            });
        }

        // Excel adds a BOM, which would become part of the first header.
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var csvContent = await reader.ReadToEndAsync(cancellationToken);

        var result = await boardConnectionService.ImportFromFileAsync(csvContent, cancellationToken);

        // Only the counts, the file contains titles of the client.
        logger.LogInformation(
            "Board file import of {FileBytes} bytes produced {ImportedCount} item(s)",
            file.Length,
            result.ImportedCount);

        return Ok(result);
    }

    /// <summary>
    /// The server sends requests to this address, so anything but Azure DevOps over HTTPS would allow SSRF.
    /// </summary>
    private static bool IsSupportedOrganizationUrl(string organizationUrl)
    {
        if (!Uri.TryCreate(organizationUrl, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        // The older address of an organisation.
        return uri.Host.Equals("dev.azure.com", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.EndsWith(".visualstudio.com", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasCsvExtension(string fileName) =>
        Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);
}
