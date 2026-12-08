using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Authentication;
using TaskManager.Application.Tasks.Create;
using TaskManager.Application.Tasks.Delete;
using TaskManager.Application.Tasks.GetById;
using TaskManager.Application.Tasks.List;
using TaskManager.Application.Tasks.Update;

namespace TaskManager.Api.Endpoints;

public static class TaskEndpoints
{
    private const string Route = "/api/tasks";

    /// <summary>Well above the largest valid task, even when its characters take several bytes each.</summary>
    private const long MaxRequestBodySize = 16 * 1024;

    public static IEndpointRouteBuilder MapTaskEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(Route)
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBodySize))
            .RequireAuthorization();

        group.MapPost("/", async (
            CreateTaskRequest request, ClaimsPrincipal principal, ISender sender, CancellationToken ct) =>
        {
            var task = await sender.Send(
                new CreateTaskCommand(
                    principal.GetUserId(), request.Title, request.Description, request.Status, request.DueDate),
                ct);

            return Results.Created($"{Route}/{task.Id}", task);
        });

        // The status is bound as text, so that an unknown value is reported on its field by the validator.
        group.MapGet("/", async (
                int? page, int? pageSize, string? status, ClaimsPrincipal principal, ISender sender,
                CancellationToken ct) =>
            Results.Ok(await sender.Send(
                new ListTasksQuery(
                    principal.GetUserId(),
                    page ?? ListTasksQuery.DefaultPage,
                    pageSize ?? ListTasksQuery.DefaultPageSize,
                    status),
                ct)));

        // An id that is not a GUID does not match the route, so it gets the usual 404.
        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal principal, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetTaskByIdQuery(principal.GetUserId(), id), ct)));

        group.MapPut("/{id:guid}", async (
                Guid id, UpdateTaskRequest request, ClaimsPrincipal principal, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(
                new UpdateTaskCommand(
                    principal.GetUserId(), id, request.Title, request.Description, request.Status, request.DueDate),
                ct)));

        group.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal principal, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteTaskCommand(principal.GetUserId(), id), ct);
            return Results.NoContent();
        });

        return endpoints;
    }
}
