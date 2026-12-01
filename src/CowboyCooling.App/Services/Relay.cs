using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace CowboyCooling.App.Services;

/// <summary>A message for the user when the relay cannot do a request.</summary>
public sealed class RelayException(string message, Exception? inner = null, bool notFound = false) : Exception(message, inner)
{
    /// <summary>The relay answered 404: it has nothing for this request (for example no release yet).</summary>
    public bool NotFound => notFound;
}

/// <summary>
/// The relay (a small Cloudflare Worker, shared with Settings Sensei, routes under /cc/). The program talks only to
/// the relay, never to the owner's accounts. Nothing goes out when the program is Offline (see Network).
/// Downloads are the same for every user: the program never sends hardware names. It matches parts on this PC.
/// </summary>
public static class Relay
{
    public const string BaseUrl = "https://sensei-relay.quiet-lantern-b36d.workers.dev";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CowboyCooling/" + ProgramUpdate.Current);
        client.DefaultRequestHeaders.Add("X-Cowboy-Cooling", "1");
        return client;
    }

    public static async Task<string> GetAsync(string path)
    {
        if (Network.WhyOffline is { } why) throw new RelayException(why);
        try
        {
            using var response = await Http.GetAsync(BaseUrl + path);
            if (!response.IsSuccessStatusCode) throw new RelayException(Message(response.StatusCode), null, response.StatusCode == HttpStatusCode.NotFound);
            return await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new RelayException("I could not reach the relay. Check your internet connection and try again.", ex);
        }
    }

    public static async Task PostAsync(string path, object body)
    {
        if (Network.WhyOffline is { } why) throw new RelayException(why);
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync(BaseUrl + path, content);
            if (!response.IsSuccessStatusCode) throw new RelayException(Message(response.StatusCode));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new RelayException("I could not reach the relay. Check your internet connection and try again.", ex);
        }
    }

    private static string Message(HttpStatusCode code) => code switch
    {
        HttpStatusCode.TooManyRequests => "Too many messages in a short time. Wait one minute and try again.",
        HttpStatusCode.ServiceUnavailable => "The mailbox is closed at the moment. Try again later.",
        HttpStatusCode.NotFound => "The relay does not know this request yet. Try again after the next update.",
        _ => $"The relay did not accept the request ({(int)code}). Try again later.",
    };
}
