
// using System.Net;
// using System.Net.Http.Json;

// namespace TeaApp.Tests;

// public class RateLimitingTests : IClassFixture<TeaAppFactory> {
//     private readonly HttpClient _client;

//     public RateLimitingTests(TeaAppFactory factory) {
//         _client = factory.CreateClient();
//     }

//     [Fact]
//     public async Task Login_ShouldReturnTooManyRequestsAfterLimitIsReached() {
//         for (int i = 0; i < 10; i++) {
//             var response = await _client.PostAsJsonAsync("/api/auth/login", new {
//                 login = "nonexistent-user",
//                 password = "WrongPassword123!"
//             });

//             Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
//         }

//         var limitedResponse = await _client.PostAsJsonAsync("/api/auth/login", new {
//             login = "nonexistent-user",
//             password = "WrongPassword123!"
//         });

//         Assert.Equal(HttpStatusCode.TooManyRequests, limitedResponse.StatusCode);
//     }

//     [Fact]
//     public async Task Register_ShouldReturnTooManyRequestsAfterLimitIsReached() {
//         for (int i = 0; i < 5; i++) {
//             var response = await _client.PostAsJsonAsync("/api/auth/register", new {
//                 userName = "RateLimitTestUser",
//                 email = "ratelimit@test.com",
//                 password = "StrongPassword123!"
//             });

//             Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
//         }

//         var limitedResponse = await _client.PostAsJsonAsync("/api/auth/register", new {
//             userName = "RateLimitTestUser",
//             email = "ratelimit@test.com",
//             password = "StrongPassword123!"
//         });

//         Assert.Equal(HttpStatusCode.TooManyRequests, limitedResponse.StatusCode);
//     }

//     [Fact]
//     public async Task Refresh_ShouldReturnTooManyRequestsAfterLimitIsReached() {
//         for (int i = 0; i < 30; i++) {
//             var response = await _client.PostAsJsonAsync("/api/auth/refresh", new {
//                 refreshToken = "invalid-refresh-token"
//             });

//             Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
//         }

//         var limitedResponse = await _client.PostAsJsonAsync("/api/auth/refresh", new {
//             refreshToken = "invalid-refresh-token"
//         });

//         Assert.Equal(HttpStatusCode.TooManyRequests, limitedResponse.StatusCode);
//     }
// }
