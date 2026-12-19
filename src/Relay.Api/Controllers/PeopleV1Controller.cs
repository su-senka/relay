using Asp.Versioning;
using System.ComponentModel.DataAnnotations;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using static Relay.Api.ServiceCollectionExtensions;

using Relay.Core.Extensions;
using Relay.Core.Features.Persons.Overview;
using Relay.Core.Features.Persons.Commands.SetDeputy;
using Relay.Core.Features.Persons.Commands.StorePersonGuid;
using Relay.Core.Features.Persons.Queries.CheckIsManager;
using Relay.Core.Features.Persons.Queries.CheckPersonExists;
using Relay.Core.Features.Persons.Queries.GetDeputy;
using Relay.Core.Features.Persons.Queries.GetPersonByGuid;
using Relay.Core.Features.Persons.Commands.SetPersonDepartment;
using Relay.Core.Features.Persons.Queries.GetPersonContact;
using Relay.Core.Features.Persons.Queries.SearchPeople;
using Relay.Core.Features.Persons.Contracts.Commands.SetDeputy;
using Relay.Core.Features.Persons.Contracts.Commands.StorePersonGuid;
using Relay.Core.Features.Persons.Contracts.Queries.CheckIsManager;
using Relay.Core.Features.Persons.Contracts.Queries.CheckPersonExists;
using Relay.Core.Features.Persons.Contracts.Queries.GetDeputy;
using Relay.Core.Features.Persons.Contracts.Queries.GetPersonByGuid;
using Relay.Core.Features.Persons.Contracts.Queries.SearchPeople;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/people")]
[Authorize]
public class PeopleV1Controller(IMediator mediator, IPersonOverviewService overview) : ControllerBase
{
    /// <summary>A person's load and delivery. The person themselves, their department's admins and super-admins only.</summary>
    [HttpGet("{guid:guid}/overview")]
    [ProducesResponseType(typeof(PersonOverview), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonOverview>> GetOverview(
        Guid guid, [FromQuery] int months = 12, [FromQuery] int? year = null, CancellationToken cancellationToken = default)
        => Ok(await overview.GetOverviewAsync(guid, months, year, cancellationToken));

    /// <summary>The person's activity per day of a year (saves and comments). Same access as the overview.</summary>
    [HttpGet("{guid:guid}/activity")]
    [ProducesResponseType(typeof(PersonActivity), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonActivity>> GetActivity(Guid guid, [FromQuery, Range(2000, 2100)] int year, CancellationToken cancellationToken = default)
        => Ok(await overview.GetActivityAsync(guid, year, cancellationToken));

    /// <summary>The person's assignments in any role, filtered by role and status.</summary>
    [HttpGet("{guid:guid}/assignments")]
    [ProducesResponseType(typeof(PersonAssignmentPage), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonAssignmentPage>> GetAssignments(
        Guid guid,
        [FromQuery] PersonRole? role = null,
        [FromQuery] PersonWorkStatus status = PersonWorkStatus.Ongoing,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 25,
        CancellationToken cancellationToken = default)
        => Ok(await overview.GetAssignmentsAsync(guid, role, status, skip, take, cancellationToken));

    /// <summary>Every member of the department with their open work. Department admins and super-admins only.</summary>
    [HttpGet("department/{departmentId:int}/workload")]
    [ProducesResponseType(typeof(IReadOnlyList<DepartmentPersonLoad>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DepartmentPersonLoad>>> GetDepartmentWorkload(int departmentId, CancellationToken cancellationToken)
        => Ok(await overview.GetDepartmentPeopleAsync(departmentId, cancellationToken));

    /// <summary>Name, e-mail and phone numbers (AD telephoneNumber, mobile) for the hover card. Any signed-in user.</summary>
    /// <summary>
    /// Puts the person into a department, or takes them out of theirs (null). Super admins may move
    /// anyone; a department admin may add someone with no department to theirs, and remove people from it.
    /// </summary>
    [HttpPut("{guid:guid}/department")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetDepartment(Guid guid, [FromBody] SetPersonDepartmentRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new SetPersonDepartmentCommand(guid, request.DepartmentId), cancellationToken);
        return NoContent();
    }

    [HttpGet("{guid:guid}/contact")]
    [ProducesResponseType(typeof(PersonContactResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonContactResponse>> GetContact(Guid guid, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetPersonContactQuery(guid), cancellationToken));

    [HttpGet("{guid}")]
    [ProducesResponseType(typeof(GetPersonByGuidResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetPersonByGuidResponse>> GetByGuid(string guid, CancellationToken cancellationToken)
    {
        var query = new GetPersonByGuidQuery(guid);
        var response = await mediator.Send(query, cancellationToken);

        if (response.Person == null)
            return NoContent();

        return Ok(response);
    }

    [HttpGet("search")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(SearchPeopleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SearchPeopleResponse>> Search(
        [FromQuery] string value,
        [FromQuery] int maxResults = 10,
        [FromQuery] int primaryLocality = 0,
        CancellationToken cancellationToken = default)
    {
        var query = new SearchPeopleQuery(value, maxResults, primaryLocality);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("{departmentId}/manager")]
    [ProducesResponseType(typeof(CheckIsManagerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckIsManagerResponse>> IsManager(int departmentId, CancellationToken cancellationToken)
    {
        if (User.IsSuperAdmin())
        {
            return Ok(new CheckIsManagerResponse { IsManager = true });
        }

        var userGuid = User.GetGuid();
        var query = new CheckIsManagerQuery(departmentId, userGuid);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("exists")]
    [ProducesResponseType(typeof(CheckPersonExistsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckPersonExistsResponse>> Exists([FromQuery] string guid, CancellationToken cancellationToken)
    {
        var query = new CheckPersonExistsQuery(guid);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("deputy")]
    [ProducesResponseType(typeof(GetDeputyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetDeputyResponse>> GetDeputy([FromQuery] Guid userGuid, CancellationToken cancellationToken)
    {
        var query = new GetDeputyQuery(userGuid);
        var response = await mediator.Send(query, cancellationToken);

        if (response.Deputy == null)
            return NoContent();

        return Ok(response);
    }

    [HttpPost("deputy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SetDeputy([FromBody] SetDeputyRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.GetGuid(), out var delegatorGuid))
            return Unauthorized();

        var command = new SetDeputyCommand(delegatorGuid, request.NewDeputy);
        await mediator.Send(command, cancellationToken);

        return Ok();
    }

    [HttpPost("store-guid")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> StoreGuid([FromBody] StorePersonGuidRequest request, CancellationToken cancellationToken)
    {
        _ = request;

        var command = new StorePersonGuidCommand(User.GetGuid());
        await mediator.Send(command, cancellationToken);

        return Created();
    }
}

public sealed record SetPersonDepartmentRequest(int? DepartmentId);
