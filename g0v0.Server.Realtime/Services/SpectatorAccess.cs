// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using Microsoft.EntityFrameworkCore;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Services;

/// <summary>
/// Checks spectator permissions against the configured Realtime database.
/// </summary>
/// <param name="context">The scoped database context for the current backend.</param>
public sealed class SpectatorAccess(DbContext context)
{
    /// <summary>
    /// Rejects unavailable accounts and blocks in either direction before a subscription is created.
    /// </summary>
    /// <param name="watcherId">The authenticated spectator.</param>
    /// <param name="targetId">The player to watch.</param>
    /// <param name="cancellationToken">The connection cancellation token.</param>
    /// <returns>A task that completes when the subscription is permitted.</returns>
    public async Task EnsureCanWatchAsync(int watcherId, int targetId, CancellationToken cancellationToken)
    {
        int active = await context.Set<User>().CountAsync(
            user => (user.Id == watcherId || user.Id == targetId) && user.IsActive,
            cancellationToken);
        if (active != (watcherId == targetId ? 1 : 2))
        {
            throw new InvalidStateException("Cannot spectate an unavailable account.");
        }

        if (await context.Set<Relationship>().AnyAsync(
            relation => relation.Type == RelationshipType.Block
                && ((relation.UserId == watcherId && relation.TargetId == targetId)
                    || (relation.UserId == targetId && relation.TargetId == watcherId)),
            cancellationToken))
        {
            throw new UserBlockedException();
        }
    }

    /// <summary>
    /// Ensures the replay token belongs to the authenticated player and requested beatmap.
    /// </summary>
    /// <param name="userId">The authenticated player.</param>
    /// <param name="scoreToken">The token issued at play start.</param>
    /// <param name="beatmapId">The beatmap being played.</param>
    /// <param name="cancellationToken">The connection cancellation token.</param>
    /// <returns>A task that completes when the token is valid.</returns>
    public async Task EnsureOwnsTokenAsync(int userId, long scoreToken, int beatmapId, CancellationToken cancellationToken)
    {
        if (!await context.Set<ScoreToken>().AnyAsync(
            token => token.Id == scoreToken && token.UserId == userId && token.BeatmapId == beatmapId,
            cancellationToken))
        {
            throw new InvalidStateException("Incorrect score token supplied.");
        }
    }
}