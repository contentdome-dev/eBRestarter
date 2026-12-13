using System.Net;
using NSubstitute;
using Shouldly;
using System.Threading.Tasks;
using Xunit;
using eBRestarter.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.Adapters.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Adapters.Authentication
{
    [Trait("Category", "Unit")]
    public class EVisitorApiAuthenticationProviderTests
    {
        [Fact]
        public async Task VerifyCredentialsAsync_ShouldReturnTrue_WhenApiCallIsSuccessful()
        {
            IRestClient mockRestClient = Substitute.For<IRestClient>();

            string testUsername = "TestUser";
            string testApiKey = "SecretKey123";

            ApiResponse fakeSuccessResponse = new()
            {
                IsSuccess = true,
                HttpStatusCode = HttpStatusCode.OK
            };

            mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(fakeSuccessResponse);

            AdapterEVisitorApiAuthenticationProvider apiUseCase = new(mockRestClient);

            ApiCredentialsCheck check = await apiUseCase.VerifyCredentialsAsync(testUsername, testApiKey);

            check.ShouldBe(ApiCredentialsCheck.Valid);

            await mockRestClient.Received(1).ExecuteGetAsync(Arg.Is<ApiRequest>(req =>
                req.Username == testUsername && req.Password == testApiKey));
        }

        [Fact]
        public async Task VerifyCredentialsAsync_ShouldReturnFalseAndSpecificMessage_WhenCredentialsAreInvalid()
        {
            IRestClient mockRestClient = Substitute.For<IRestClient>();

            ApiResponse fakeUnauthorizedResponse = new()
            {
                IsSuccess = false,
                HttpStatusCode = HttpStatusCode.Unauthorized
            };

            mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(fakeUnauthorizedResponse);

            AdapterEVisitorApiAuthenticationProvider apiUseCase = new(mockRestClient);

            ApiCredentialsCheck check = await apiUseCase.VerifyCredentialsAsync("WrongUser", "WrongKey");

            check.ShouldBe(ApiCredentialsCheck.InvalidCredentials);
        }

        [Fact]
        public async Task VerifyCredentialsAsync_ShouldReturnFalseAndErrorMessage_OnGeneralApiError()
        {
            IRestClient mockRestClient = Substitute.For<IRestClient>();

            string systemErrorMessage = "Connection timed out.";

            ApiResponse fakeGeneralErrorResponse = new()
            {
                IsSuccess = false,
                HttpStatusCode = HttpStatusCode.InternalServerError,
                ErrorKind = ApiErrorKind.HttpError,
                ErrorMessage = systemErrorMessage
            };

            mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(fakeGeneralErrorResponse);

            AdapterEVisitorApiAuthenticationProvider apiUseCase = new(mockRestClient);

            ApiCredentialsCheck check = await apiUseCase.VerifyCredentialsAsync("User", "Key");

            check.ShouldBe(ApiCredentialsCheck.ConnectionFailed);
        }
    }
}
