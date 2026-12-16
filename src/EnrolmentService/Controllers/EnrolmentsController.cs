using EnrolmentService.DTOs;
using EnrolmentService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnrolmentService.Controllers;

[Authorize]
[ApiController]
[Route("api/enrolments")]
[Produces("application/json")]
public sealed class EnrolmentsController : ControllerBase
{
    private readonly EnrolmentAppService _service;

    public EnrolmentsController(EnrolmentAppService service)
    {
        _service = service;
    }

    /// <summary>Create a new training enrolment and reserve seats via gRPC.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(EnrolmentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create([FromBody] CreateEnrolmentRequest request, CancellationToken ct)
    {
        var (status, body) = await _service.CreateAsync(request, ct);
        return StatusCode(status, body);
    }

    /// <summary>Retrieve an enrolment by ID.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(EnrolmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetById([FromRoute] string id)
    {
        var (status, body) = _service.GetById(id);
        return StatusCode(status, body);
    }

    /// <summary>Update seat count (1..5) for an active enrolment (Admin only).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(EnrolmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Update([FromRoute] string id, [FromBody] UpdateEnrolmentRequest request, CancellationToken ct)
    {
        var (status, body) = await _service.UpdateAsync(id, request, ct);
        return StatusCode(status, body);
    }

    /// <summary>Cancel an enrolment and release seats back to Service B (Admin only).</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    [ProducesResponseType(typeof(EnrolmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Cancel([FromRoute] string id, CancellationToken ct)
    {
        var (status, body) = await _service.CancelAsync(id, ct);
        return StatusCode(status, body);
    }

    /// <summary>Reset enrolments and resource capacities to initial assignment state (Admin only).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        var (status, body) = await _service.ResetAsync(ct);
        return StatusCode(status, body);
    }
}
