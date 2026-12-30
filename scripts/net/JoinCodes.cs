using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Wardline;

/// <summary>A place in a game: where its server is and the ticket that lets this player in.</summary>
public sealed record GamePlace(string Code, string Scene, string Address, int Port, string Ticket);

/// <summary>Asks the join code service to start a game or to find one. See infra/online/template.yaml.</summary>
public static class JoinCodes
{
    /// <summary>The missions and operations a game may be asked to load.</summary>
    private static readonly System.Text.RegularExpressions.Regex Scenes =
        new(@"^(mission([1-9]|1[0-2])|operations/[a-z_]{1,40})\z");

    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 4096 };

    /// <summary>True for a mission or operation this game can load.</summary>
    public static bool IsScene(string scene) => scene != null && Scenes.IsMatch(scene);

    /// <summary>Starts a game of a mission; returns the place, or why there is none.</summary>
    public static Task<(GamePlace Place, string Error)> Host(string url, string scene) =>
        Ask(url, new { action = "host", scene });

    /// <summary>Finds the game with a code; returns the place, or why there is none.</summary>
    public static Task<(GamePlace Place, string Error)> Join(string url, string code) =>
        Ask(url, new { action = "join", code });

    /// <summary>
    /// Sends one request, with the access key from WARDLINE_ONLINE_KEY, which the service requires. Only https
    /// is used, except to this computer.
    /// </summary>
    private static async Task<(GamePlace, string)> Ask(string url, object request)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri address) || address.Scheme != "https" && !address.IsLoopback)
            return (null, "No join code service is set");
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
            using var message = new HttpRequestMessage(HttpMethod.Post, address) { Content = content };
            string key = System.Environment.GetEnvironmentVariable("WARDLINE_ONLINE_KEY")?.Trim();
            if (!string.IsNullOrEmpty(key))
                message.Headers.TryAddWithoutValidation("x-wardline-key", key);
            using HttpResponseMessage response = await Client.SendAsync(message);
            using JsonDocument reply = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            JsonElement body = reply.RootElement;
            if (!response.IsSuccessStatusCode)
                return (null, body.TryGetProperty("error", out JsonElement error) ? error.GetString() : "The service refused");
            var place = new GamePlace(body.GetProperty("code").GetString(), body.GetProperty("scene").GetString(),
                body.GetProperty("address").GetString(), body.GetProperty("port").GetInt32(), body.GetProperty("ticket").GetString());
            return IsScene(place.Scene) ? (place, null) : (null, "That game needs a newer version");
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException
            or System.Collections.Generic.KeyNotFoundException or InvalidOperationException)
        {
            return (null, "The join code service did not answer");
        }
    }
}
