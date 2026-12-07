
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

namespace TeaApp.Tests;

public class GlobalExceptionHandlerTests(TeaAppFactory factory) : IClassFixture<TeaAppFactory> {
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GlobalExceptionHandler_ShouldReturnSafeProblemDetails() {
        // Act
        var response = await _client.GetAsync("/test/throw");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType
        );

        var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problemDetails);
        Assert.Equal(500, problemDetails.Status);
        Assert.Equal("An unexpected error occurred.", problemDetails.Title);

        Assert.Contains("Reference:", problemDetails.Detail);
        Assert.DoesNotContain(
            "Sensitive exception details",
            problemDetails.Detail ?? ""
        );
    }
}
