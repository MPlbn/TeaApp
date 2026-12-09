using TeaApp.Api.Models;

namespace TeaApp.Api.Services.Requests.Mappers;

public interface IRequestResponseMapper {
    RequestType Type { get; }

    Task<Dictionary<int, object>> MapManyAsync(IEnumerable<Request> requests, CancellationToken cancellationToken = default);
}