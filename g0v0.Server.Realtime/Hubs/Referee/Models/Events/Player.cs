// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Multiplayer.MatchTypes.TeamVersus;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// Represents a player in the room.
/// </summary>
public class Player
{
    internal Player(MultiplayerRoomUser user)
    {
        if (user.Role != MultiplayerRoomUserRole.Player)
        {
            throw new ArgumentException("Unexpected room role.", nameof(user));
        }

        UserId = user.UserID;

        Status = user.State switch
        {
            MultiplayerUserState.WaitingForLoad or MultiplayerUserState.Loaded or MultiplayerUserState.ReadyForGameplay => MatchUserStatus.Ready,
            MultiplayerUserState.Results => MatchUserStatus.FinishedPlay,
            _ => user.State.ToMatchUserStatus() ?? MatchUserStatus.Idle,
        };

        Style = new Style
        {
            RulesetId = user.RulesetId,
            BeatmapId = user.BeatmapId,
        };
        UserMods = user.Mods.Select(RefereeMod.FromAPIMod).ToArray();

        if (user.MatchState is TeamVersusUserState teamVersusUserState)
        {
            Team = (MatchTeam)teamVersusUserState.TeamID;
        }
    }

    /// <summary>
    /// Gets or sets the ID of the player.
    /// </summary>
    [JsonPropertyName("user_id")]
    public int UserId { get; set; }

    /// <summary>
    /// Gets or sets the player's current status.
    /// </summary>
    /// <seealso cref="IRefereeHubClient.UserStatusChanged"/>
    [JsonPropertyName("status")]
    public MatchUserStatus Status { get; set; }

    /// <summary>
    /// Gets or sets the player's current selected style.
    /// Only applicable if the current <see cref="PlaylistItem"/> enabled <see cref="PlaylistItem.Freestyle"/>.
    /// </summary>
    /// <seealso cref="IRefereeHubClient.UserStyleChanged"/>
    [JsonPropertyName("style")]
    public Style Style { get; set; } = new Style();

    /// <summary>
    /// Gets or sets the player's current selected mods.
    /// Only applicable if the current <see cref="PlaylistItem"/> specifies any <see cref="PlaylistItem.AllowedMods"/>.
    /// </summary>
    /// <seealso cref="IRefereeHubClient.UserModsChanged"/>
    [JsonPropertyName("mods")]
    public RefereeMod[] UserMods { get; set; } = [];

    /// <summary>
    /// Gets or sets the player's current team.
    /// Only applicable if the room is in <see cref="MatchType.TeamVersus"/>.
    /// </summary>
    /// <seealso cref="IRefereeHubClient.UserTeamChanged"/>
    [JsonPropertyName("team")]
    public MatchTeam? Team { get; set; }
}