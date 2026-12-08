using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace ChessEngine.Lichess;

public sealed class LichessClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _baseUrl = "https://lichess.org/api";
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public LichessClient(string apiToken)
    {
        _http = new HttpClient();
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiToken);
        _http.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("chess-engine-bot", "1.0"));
    }

    public async Task<Account> GetAccountAsync(CancellationToken ct = default)
    {
        using var resp = await _http.GetAsync($"{_baseUrl}/account", ct);
        resp.EnsureSuccessStatusCode();
        string json = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<Account>(json, _jsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize account");
    }

    public async IAsyncEnumerable<Challenge> StreamChallengesAsync(
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var resp = await _http.GetAsync($"{_baseUrl}/challenge/stream", ct);
        resp.EnsureSuccessStatusCode();

        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (!ct.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(ct);
            if (line == null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            Challenge? challenge = null;
            try
            {
                challenge = JsonSerializer.Deserialize<Challenge>(line, _jsonOptions);
            }
            catch (JsonException)
            {
                // Ignore malformed lines in the event stream
            }
            if (challenge != null)
                yield return challenge;
        }
    }

    public async Task AcceptChallengeAsync(string challengeId, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync(
            $"{_baseUrl}/challenge/{challengeId}/accept",
            null, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async IAsyncEnumerable<GameEvent> StreamGameAsync(
        string gameId,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var resp = await _http.GetAsync($"{_baseUrl}/stream/game/{gameId}", ct);
        resp.EnsureSuccessStatusCode();

        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (!ct.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(ct);
            if (line == null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            GameEvent? evt = null;
            try
            {
                evt = JsonSerializer.Deserialize<GameEvent>(line, _jsonOptions);
            }
            catch (JsonException)
            {
                // Ignore malformed lines
            }
            if (evt != null)
                yield return evt;
        }
    }

    public async Task MakeMoveAsync(string gameId, string uciMove, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync(
            $"{_baseUrl}/bot/game/{gameId}/move/{uciMove}",
            null, ct);
        resp.EnsureSuccessStatusCode();
    }

    public void Dispose()
    {
        _http.Dispose();
        GC.SuppressFinalize(this);
    }
}
