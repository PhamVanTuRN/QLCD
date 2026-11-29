using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QLCD.Application.Features.MemberChanges;
using QLCD.Domain.Entities;
using QLCD.Domain.Security;

namespace QLCD.Api.Controllers;

[ApiController, Route("api/v1/member-changes"), Authorize(Roles = SecurityRoles.Staff)]
public sealed class MemberChangesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(int page = 1, int pageSize = 50, string? search = null, MemberChangeState? state = null,
        string view = "all", Guid? memberId = null) => Ok(new { success = true, data = await mediator.Send(new MemberChangeQuery(page, pageSize, search, state, view, memberId), HttpContext.RequestAborted) });
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id) => Ok(new { success = true, data = await mediator.Send(new MemberChangeQuery(Id: id, Trace: HttpContext.TraceIdentifier), HttpContext.RequestAborted) });
    [HttpGet("destinations")]
    public async Task<IActionResult> Destinations(int page = 1, string? search = null) => Ok(await mediator.Send(new MemberChangeDestinationsQuery(page, search), HttpContext.RequestAborted));
    [HttpGet("notifications")]
    public async Task<IActionResult> Notifications(int page = 1) => Ok(await mediator.Send(new MemberNotificationsQuery(page), HttpContext.RequestAborted));
    [HttpPost("notifications/{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id) => Ok(new { success = true, data = await mediator.Send(new ReadMemberNotificationCommand(id), HttpContext.RequestAborted) });
    [HttpGet("members/{memberId:guid}/records")]
    public async Task<IActionResult> MemberRecords(Guid memberId, string module, int page = 1) => Ok(await mediator.Send(new MemberPersonalHistoryQuery(memberId,module,page,HttpContext.TraceIdentifier), HttpContext.RequestAborted));
    [HttpGet("report")]
    public async Task<IActionResult> Report([FromQuery] DateTime? asOf) => Ok(new { success = true, data = await mediator.Send(new MemberChangeReportQuery(asOf), HttpContext.RequestAborted) });
    [HttpPost]
    public async Task<IActionResult> Create(MemberChangeCommand body) => Ok(new { success = true, data = await mediator.Send(body with { Id = null, Action = MemberChangeAction.Create, Trace = HttpContext.TraceIdentifier }, HttpContext.RequestAborted) });
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Edit(Guid id, MemberChangeCommand body) => Ok(new { success = true, data = await mediator.Send(body with { Id = id, Action = MemberChangeAction.Edit, Trace = HttpContext.TraceIdentifier }, HttpContext.RequestAborted) });
    [HttpPost("{id:guid}/{verb}")]
    public async Task<IActionResult> Act(Guid id, string verb, MemberChangeActionBody body)
    {
        if (!Enum.TryParse<MemberChangeAction>(verb, true, out var operation)
            || operation is MemberChangeAction.Create or MemberChangeAction.Edit or MemberChangeAction.CreateAndSubmit || !Enum.IsDefined(operation)) return BadRequest();
        return Ok(new { success = true, data = await mediator.Send(new MemberChangeCommand { Id = id, Version = body.Version, Comment = body.Comment, Action = operation, Trace = HttpContext.TraceIdentifier }, HttpContext.RequestAborted) });
    }
}
public sealed class MemberChangeActionBody
{
    public Guid Version { get; init; }
    [System.ComponentModel.DataAnnotations.StringLength(1000)]
    public string? Comment { get; init; }
}
