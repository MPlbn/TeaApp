using TeaApp.Api.Data;
using TeaApp.Api.DTOs.PublishRequest;
using TeaApp.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace TeaApp.Api.Services.Requests.Mappers;

public class PublishRequestResponseMapper(TeaDbContext dbContext) : IRequestResponseMapper {
    private readonly TeaDbContext _dbContext = dbContext;
    public RequestType Type => RequestType.Publish;
    public async Task<Dictionary<int, object>> MapManyAsync(IEnumerable<Request> requests, CancellationToken cancellationToken = default) {
        var requestIds = requests
            .Select(request => request.Id)
            .ToList();

        var publishRequests = await _dbContext.PublishRequestSet
            .AsNoTracking()
            .Where(publishRequest => requestIds.Contains(publishRequest.Id))
            .ToListAsync(cancellationToken);

        return publishRequests.ToDictionary(
            publishRequest => publishRequest.Id,
            publishRequest => (object)new PublishRequestDetailsDTO {
                TeaId = publishRequest.TeaId
            }
        );
    }
}