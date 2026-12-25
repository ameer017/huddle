using System.Text.Json;
using Domain.Activities;

namespace Application.Tests.Activities;

internal static class ActivityPayloadAssert
{
    public static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    public static string Compact(string json) => json.Replace(" ", "", StringComparison.Ordinal);

    public static void HasNoInternalSecrets(string json)
    {
        Assert.DoesNotContain("guestSessionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secretState", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tokenHash", json, StringComparison.OrdinalIgnoreCase);
    }

    public static void TriviaHidesAnswer(string json, int correctIndex)
    {
        var snapshot = Parse(json);
        var publicState = snapshot.GetProperty("publicState");
        HasNoInternalSecrets(json);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("correctIndex").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("answers").ValueKind);
        Assert.DoesNotContain(
            $"\"correctIndex\":{correctIndex}",
            Compact(json),
            StringComparison.OrdinalIgnoreCase
        );
        AssertPlayersHaveNoRole(snapshot);
    }

    public static void WouldYouRatherHidesVotes(string json, string? allowedPrivateVote)
    {
        var snapshot = Parse(json);
        var publicState = snapshot.GetProperty("publicState");
        HasNoInternalSecrets(json);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votes").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votesA").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votesB").ValueKind);
        var privateVote = snapshot.GetProperty("privateState").GetProperty("vote");
        if (allowedPrivateVote is null)
        {
            Assert.Equal(JsonValueKind.Null, privateVote.ValueKind);
            Assert.DoesNotContain("\"vote\":\"a\"", Compact(json), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"vote\":\"b\"", Compact(json), StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Equal(allowedPrivateVote, privateVote.GetString());
        }

        AssertPlayersHaveNoRole(snapshot);
    }

    public static void ImpostorHidesSecrets(
        string json,
        string word,
        bool viewerIsImpostor,
        bool cluesRevealed,
        bool votesRevealed
    )
    {
        var snapshot = Parse(json);
        var publicState = snapshot.GetProperty("publicState");
        HasNoInternalSecrets(json);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("impostorPublicId").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("word").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("outcome").ValueKind);
        if (!votesRevealed)
        {
            Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votes").ValueKind);
        }

        if (!cluesRevealed)
        {
            Assert.Equal(JsonValueKind.Null, publicState.GetProperty("clues").ValueKind);
        }

        if (viewerIsImpostor)
        {
            Assert.Equal(
                JsonValueKind.Null,
                snapshot.GetProperty("privateState").GetProperty("word").ValueKind
            );
            Assert.DoesNotContain(word, json, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain(word, publicState.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var category = publicState.GetProperty("category").GetString();
        Assert.False(string.IsNullOrWhiteSpace(category));
        foreach (var candidate in ImpostorCatalog.WordsInCategory(category!))
        {
            Assert.DoesNotContain(
                candidate,
                publicState.GetRawText(),
                StringComparison.OrdinalIgnoreCase
            );
            if (viewerIsImpostor)
            {
                Assert.DoesNotContain(candidate, json, StringComparison.OrdinalIgnoreCase);
            }
        }

        AssertPlayersHaveNoRole(snapshot);
    }

    public static void AssertPlayersHaveNoRole(JsonElement snapshot)
    {
        foreach (var player in snapshot.GetProperty("players").EnumerateArray())
        {
            Assert.False(player.TryGetProperty("role", out _));
        }
    }

    public static void ScoresAreZero(JsonElement snapshot)
    {
        foreach (var player in snapshot.GetProperty("players").EnumerateArray())
        {
            Assert.Equal(0, player.GetProperty("score").GetInt32());
        }
    }
}
