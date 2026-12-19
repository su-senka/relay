using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Sections.Commands.CreateSection;
using Relay.Core.Features.Sections.Commands.DeleteSection;
using Relay.Core.Features.Sections.Commands.UpdateSection;
using Relay.Core.Features.Sections.Queries.CheckSectionNameExists;
using Relay.Core.Features.Sections.Queries.CheckHasAssignments;
using Relay.Core.Features.Sections.Queries.CountSections;
using Relay.Core.Features.Sections.Queries.GetAllSections;
using Relay.Core.Features.Sections.Queries.GetSectionById;
using Relay.Core.Features.Sections.Queries.GetSectionStatistics;
using Relay.Core.Features.Sections.Queries.SearchSections;
using Relay.Core.Features.Sections.Contracts.Commands.CreateSection;
using Relay.Core.Features.Sections.Contracts.Commands.GetSectionStatistics;
using Relay.Core.Features.Sections.Contracts.Commands.UpdateSection;
using Relay.Core.Features.Sections.Contracts.Queries.CheckSectionNameExists;
using Relay.Core.Features.Sections.Contracts.Queries.CheckHasAssignments;
using Relay.Core.Features.Sections.Contracts.Queries.CountSections;
using Relay.Core.Features.Sections.Contracts.Queries.GetAllSections;
using Relay.Core.Features.Sections.Contracts.Queries.GetSectionById;
using Relay.Core.Features.Sections.Contracts.Queries.SearchSections;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/sections")]
[Authorize]
public class SectionsV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetAllSectionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAllSectionsResponse>> GetAll([FromQuery] int departmentId, CancellationToken cancellationToken)
    {
        var query = new GetAllSectionsQuery(departmentId);
        var response = await mediator.Send(query, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(GetSectionByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetSectionByIdResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var query = new GetSectionByIdQuery(id);
        var response = await mediator.Send(query, cancellationToken);
        if (response.Section == null)
            return NoContent();
        return Ok(response);
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(SearchSectionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SearchSectionsResponse>> Search([FromQuery] string searchString, [FromQuery] int departmentId, [FromQuery] int maxResults = 5, CancellationToken cancellationToken = default)
    {
        var query = new SearchSectionsQuery(searchString, departmentId, maxResults);
        var response = await mediator.Send(query, cancellationToken);
        return Ok(response);
    }

    [HttpGet("count")]
    [ProducesResponseType(typeof(CountSectionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CountSectionsResponse>> Count([FromQuery] int departmentId, CancellationToken cancellationToken)
    {
        var query = new CountSectionsQuery(departmentId);
        var response = await mediator.Send(query, cancellationToken);
        return Ok(response);
    }

    [HttpGet("exists")]
    [ProducesResponseType(typeof(CheckSectionNameExistsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckSectionNameExistsResponse>> CheckNameExists([FromQuery] string name, [FromQuery] int departmentId, CancellationToken cancellationToken)
    {
        var query = new CheckSectionNameExistsQuery(name, departmentId);
        var response = await mediator.Send(query, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id}/has-assignments")]
    [ProducesResponseType(typeof(CheckHasAssignmentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckHasAssignmentsResponse>> CheckHasAssignments(int id, CancellationToken cancellationToken)
    {
        var query = new CheckHasAssignmentsQuery(id);
        var response = await mediator.Send(query, cancellationToken);
        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Create([FromBody] CreateSectionRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateSectionCommand(request.Name, request.DepartmentId);
        await mediator.Send(command, cancellationToken);
        return Created();
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSectionRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateSectionCommand(id, request.Name);
        await mediator.Send(command, cancellationToken);
        return Ok();
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var command = new DeleteSectionCommand(id);
        await mediator.Send(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("statistics")]
    [ProducesResponseType(typeof(GetSectionStatisticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetSectionStatisticsResponse>> GetStatistics([FromBody] GetSectionStatisticsRequest request, CancellationToken cancellationToken)
    {
        var query = new GetSectionStatisticsQuery(request);
        var response = await mediator.Send(query, cancellationToken);
        return Ok(response);
    }
}
