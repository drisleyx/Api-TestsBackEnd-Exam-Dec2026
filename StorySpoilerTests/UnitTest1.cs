
using NUnit.Framework;
using RestSharp;
using RestSharp.Authenticators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using ApiTests.DTOs;

namespace ApiTests
{
    [TestFixture]
    [NonParallelizable]
    public class BaseTest
    {
        protected static RestClient client;
        protected static string token;

        private static string storyId;

        private const string baseUrl = "http://144.91.123.158:100/";

        private static readonly JsonSerializerOptions jsonOptions =
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

        private static string FindToken(JsonElement element)
        {
            string[] tokenNames =
            {
                "token",
                "accessToken",
                "jwt",
                "jwtToken",
                "access_token"
            };

            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (tokenNames.Contains(
                        property.Name,
                        StringComparer.OrdinalIgnoreCase))
                    {
                        if (property.Value.ValueKind ==
                            JsonValueKind.String)
                        {
                            return property.Value.GetString();
                        }
                    }
                }

                foreach (var property in element.EnumerateObject())
                {
                    string result = FindToken(property.Value);

                    if (!string.IsNullOrWhiteSpace(result))
                        return result;
                }
            }

            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    string result = FindToken(item);

                    if (!string.IsNullOrWhiteSpace(result))
                        return result;
                }
            }

            return null;
        }

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            var authClient = new RestClient(baseUrl);

            var loginRequest = new RestRequest(
                "/api/User/Authentication", Method.Post);

            loginRequest.AddJsonBody(new
            {
                username = "dilyaa",
                password = "didi1234"
            });

            var loginResponse =
                await authClient.ExecuteAsync(loginRequest);

            Assert.That(
                loginResponse.IsSuccessful,
                Is.True,
                $"Login failed! Status: {loginResponse.StatusCode}. " +
                $"Response: {loginResponse.Content}");

            Assert.That(
                loginResponse.Content,
                Is.Not.Null.And.Not.Empty,
                "Login response is empty!");

            try
            {
                using var document =
                    JsonDocument.Parse(loginResponse.Content);

                token = FindToken(document.RootElement);
            }
            catch (JsonException)
            {
                token = loginResponse.Content.Trim().Trim('"');
            }

            if (!string.IsNullOrWhiteSpace(token) &&
                token.StartsWith(
                    "Bearer ",
                    StringComparison.OrdinalIgnoreCase))
            {
                token = token.Substring(7).Trim();
            }

            Assert.That(
                token,
                Is.Not.Null.And.Not.Empty,
                "JWT token was not found in Login response. " +
                "Check the actual response structure.");

            var options = new RestClientOptions(baseUrl)
            {
                Authenticator = new JwtAuthenticator(token)
            };

            client = new RestClient(options);

            authClient.Dispose();
        }

        [Test, Order(1)]
        public async Task Create_Story_Test()
        {
            var story = new StoryDTO
            {
                Title = "Game of Thrones",
                Description = "A story about the Iron Throne",
                Url = "https://example.com/image.jpg"
            };

            var request = new RestRequest(
                "/api/Story/Create", Method.Post);

            request.AddJsonBody(story);

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.Created));

            var responseData =
                JsonSerializer.Deserialize<ApiResponseDTO>(
                    response.Content, jsonOptions);

            Assert.That(responseData, Is.Not.Null);
            Assert.That(responseData.StoryId,
                Is.Not.Null.And.Not.Empty);

            Assert.That(responseData.Msg,
                Is.EqualTo("Successfully created!"));

            storyId = responseData.StoryId;
        }

        [Test, Order(2)]
        public async Task Edit_Story_Test()
        {
            Assert.That(storyId, Is.Not.Null.And.Not.Empty);

            var editedStory = new StoryDTO
            {
                Title = "Game of Thrones Edited",
                Description = "Updated story description",
                Url = "https://example.com/edited-image.jpg"
            };

            var request = new RestRequest(
                "/api/Story/Edit/{storyId}", Method.Put);

            request.AddUrlSegment("storyId", storyId);
            request.AddJsonBody(editedStory);

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.OK));

            var responseData =
                JsonSerializer.Deserialize<ApiResponseDTO>(
                    response.Content, jsonOptions);

            Assert.That(responseData.Msg,
                Does.Contain("Successfully edited"));
        }

        [Test, Order(3)]
        public async Task Get_All_Stories_Test()
        {
            var request = new RestRequest(
                "/api/Story/All", Method.Get);

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.OK));

            Assert.That(response.Content,
                Is.Not.Null.And.Not.Empty);

            using (var document =
                   JsonDocument.Parse(response.Content))
            {
                Assert.That(
                    document.RootElement.ValueKind,
                    Is.EqualTo(JsonValueKind.Array));

                Assert.That(
                    document.RootElement.GetArrayLength(),
                    Is.GreaterThan(0));
            }
        }

        [Test, Order(4)]
        public async Task Delete_Story_Test()
        {
            Assert.That(storyId, Is.Not.Null.And.Not.Empty);

            var request = new RestRequest(
                "/api/Story/Delete/{storyId}", Method.Delete);

            request.AddUrlSegment("storyId", storyId);

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.OK));

            var responseData =
                JsonSerializer.Deserialize<ApiResponseDTO>(
                    response.Content, jsonOptions);

            Assert.That(responseData.Msg,
                Is.EqualTo("Deleted successfully!"));
        }

        [Test, Order(5)]
        public async Task Create_Story_Without_Required_Fields_Test()
        {
            var request = new RestRequest(
                "/api/Story/Create", Method.Post);

            request.AddJsonBody(
                new Dictionary<string, string>());

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test, Order(6)]
        public async Task Edit_Non_Existing_Story_Test()
        {
            var story = new StoryDTO
            {
                Title = "Non-existing story",
                Description = "This story does not exist",
                Url = null
            };

            var request = new RestRequest(
                "/api/Story/Edit/{storyId}", Method.Put);

            request.AddUrlSegment(
                "storyId",
                "000000000000000000000000");

            request.AddJsonBody(story);

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.NotFound));

            var responseData =
                JsonSerializer.Deserialize<ApiResponseDTO>(
                    response.Content, jsonOptions);

            Assert.That(responseData.Msg,
                Does.Contain("No spoilers"));
        }

        [Test, Order(7)]
        public async Task Delete_Non_Existing_Story_Test()
        {
            var request = new RestRequest(
                "/api/Story/Delete/{storyId}", Method.Delete);

            request.AddUrlSegment(
                "storyId",
                "000000000000000000000000");

            var response = await client.ExecuteAsync(request);

            Assert.That(response.StatusCode,
                Is.EqualTo(HttpStatusCode.BadRequest));

            var responseData =
                JsonSerializer.Deserialize<ApiResponseDTO>(
                    response.Content, jsonOptions);

            Assert.That(
                responseData.Msg,
                Is.EqualTo(
                    "Unable to delete this story spoiler!"));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            client?.Dispose();
        }
    }
}
