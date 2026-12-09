using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TeaApp.Api.Data;
using TeaApp.Api.DTOs;
using TeaApp.Api.DTOs.Request;
using TeaApp.Api.Models;
using TeaApp.Api.Services.Requests.Handlers;
using TeaApp.Api.Services.Requests.Mappers;

namespace TeaApp.Api.Services.Requests;

public class RequestService(
        TeaDbContext dbContext,
        IEnumerable<IRequestHandler> handlers,
        IEnumerable<IRequestCreationHandler> creationHandlers,
        IEnumerable<IRequestResponseMapper> mappers
    ) {
    private readonly TeaDbContext _dbContext = dbContext;
    private readonly IEnumerable<IRequestHandler> _handlers = handlers;
    private readonly IEnumerable<IRequestCreationHandler> _creationHandlers = creationHandlers;
    private readonly IEnumerable<IRequestResponseMapper> _mappers = mappers;

    private readonly string _AUTOMATIC_ACCEPT_MESSAGE = "Zaakceptowano automatycznie.";

    public async Task ResolveRequestAsync(
        int requestId,
        RequestStatus status,
        string adminId,
        string resolutionMessage,
        CancellationToken cancellationToken = default
    ) {
        if (status != RequestStatus.Accepted && status != RequestStatus.Rejected) {
            throw new ArgumentException("Invalid resolution status.", nameof(status));
        }

        var transaction = _dbContext.Database.CurrentTransaction == null ? await _dbContext.Database.BeginTransactionAsync(cancellationToken) : null;

        try {
            var request = await _dbContext.RequestSet.FirstOrDefaultAsync(xRequest => xRequest.Id == requestId, cancellationToken)
            ?? throw new KeyNotFoundException("Request not found.");

            var now = DateTime.UtcNow;

            var updatedRows = await _dbContext.RequestSet
                .Where(xRequest => xRequest.Id == requestId && xRequest.Status == RequestStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(xRequest => xRequest.Status, status)
                    .SetProperty(xRequest => xRequest.ResolvingAdminId, adminId)
                    .SetProperty(xRequest => xRequest.ResolvedAt, now)
                    .SetProperty(xRequest => xRequest.ResolutionMessage, resolutionMessage),
                    cancellationToken);

            if (updatedRows == 0) throw new InvalidOperationException("Request has already been resolved");


            var handler = _handlers.FirstOrDefault(xRequest => xRequest.Type == request.Type)
            ?? throw new KeyNotFoundException($"Hanlder for request Type {request.Type} not found");

            await handler.HandleAsync(request, status, cancellationToken);

            request.Status = status;
            request.ResolvingAdminId = adminId;
            request.ResolvedAt = DateTime.UtcNow;
            request.ResolutionMessage = resolutionMessage;

            await _dbContext.SaveChangesAsync(cancellationToken);

            if (transaction != null) await transaction.CommitAsync(cancellationToken);
        }
        catch {
            if (transaction != null) await transaction.RollbackAsync(cancellationToken);

            throw;
        }
        finally {
            if (transaction != null) await transaction.DisposeAsync();
        }

    }
    public async Task<PagintatedResponseDTO<RequestListResponseDTO>> GetPendingRequestsAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) {

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _dbContext.RequestSet
            .AsNoTracking()
            .Where(request => request.Status == RequestStatus.Pending);



        var totalCount = await query.CountAsync(cancellationToken);

        var requests = await query
            .Include(request => request.Owner)
            .Include(request => request.ResolvingAdmin)
            .OrderBy(request => request.CreatedAt)
            .ThenBy(request => request.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var mappedRequests = await MapRequestsToDTOAsync(requests, cancellationToken);

        return new PagintatedResponseDTO<RequestListResponseDTO> {
            Items = mappedRequests,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<PagintatedResponseDTO<RequestListResponseDTO>> GetUserRequestsAsync(
        string ownerId,
        RequestType? requestType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) {

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _dbContext.RequestSet
            .AsNoTracking()
            .Where(request => request.OwnerId == ownerId);

        if (requestType.HasValue) {
            query = query.Where(request => request.Type == requestType.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var requests = await query
            .Include(request => request.Owner)
            .Include(request => request.ResolvingAdmin)
            .OrderBy(request => request.CreatedAt)
            .ThenBy(request => request.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var mappedRequests = await MapRequestsToDTOAsync(requests, cancellationToken);

        return new PagintatedResponseDTO<RequestListResponseDTO> {
            Items = mappedRequests,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task CreateRequestAsync(
        RequestType type,
        JsonElement details,
        string ownerId,
        bool isAdmin,
        CancellationToken cancellationToken
    ) {

        if (!Enum.IsDefined<RequestType>(type)) {
            throw new ArgumentException("Invalid request type.");
        }

        var handler = _creationHandlers.FirstOrDefault(xHandler => xHandler.Type == type)
        ?? throw new InvalidOperationException($"No creation handler registered for request type {type}");

        await handler.IsRequestForThisResourceAlreadyCreated(details, cancellationToken);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var owner = await _dbContext.Users
            .Where(user => user.Id == ownerId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        var request = new Request {
            Type = type,
            Status = RequestStatus.Pending,
            OwnerId = ownerId,
            Owner = owner,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.RequestSet.Add(request);

        await handler.CreateDetailsAsync(request, details, cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (isAdmin) {
            await ResolveRequestAsync(request.Id, RequestStatus.Accepted, ownerId, _AUTOMATIC_ACCEPT_MESSAGE, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
    public async Task DeleteRequestAsync(int requestId, string userId, CancellationToken cancellationToken) {
        var request = await _dbContext.RequestSet
            .Where(xRequest => xRequest.Id == requestId && xRequest.OwnerId == userId)
            .FirstOrDefaultAsync(cancellationToken);

        if (request == null) {
            throw new KeyNotFoundException("Request not found.");
        }

        if (request.Status != RequestStatus.Pending) {
            throw new InvalidOperationException("Only pending requests can be deleted.");
        }

        _dbContext.RequestSet.Remove(request);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> IsPendingRequestAlreadyPresent(
        RequestType type,
        string targetId,
        CancellationToken cancellationToken) {

        var handler = _handlers.FirstOrDefault(xHandler => xHandler.Type == type)
        ?? throw new InvalidOperationException($"No handler registered for request type {type}");

        return await handler.IsPendingRequestAlreadyPresent(targetId, cancellationToken);
    }

    private async Task<List<RequestListResponseDTO>> MapRequestsToDTOAsync(List<Request> requests, CancellationToken cancellationToken) {
        var mappedDetails = new Dictionary<int, object>();

        foreach (var group in requests.GroupBy(request => request.Type)) {
            var mapper = _mappers.FirstOrDefault(mapper => mapper.Type == group.Key)
            ?? throw new InvalidOperationException($"Mapper for request type {group.Key} not found.");

            var details = await mapper.MapManyAsync(group.ToList(), cancellationToken);

            foreach (var detail in details) {
                mappedDetails.Add(detail.Key, detail.Value);
            }
        }

        return requests.Select(request => {
            if (!mappedDetails.TryGetValue(request.Id, out var details)) {
                throw new InvalidOperationException(
                    $"Details for request {request.Id} not found."
                );
            }

            return new RequestListResponseDTO {
                Id = request.Id,
                Type = request.Type,
                Status = request.Status,
                OwnerId = request.OwnerId,
                OwnerUserName = request.Owner?.UserName ?? "Unknown",
                CreatedAt = request.CreatedAt,
                ResolvedAt = request.ResolvedAt,
                ResolutionMessage = request.ResolutionMessage,
                Details = details,
                ResolverUserName = request.ResolvingAdmin?.UserName ?? "Unknown"
            };
        }).ToList();
    }
}