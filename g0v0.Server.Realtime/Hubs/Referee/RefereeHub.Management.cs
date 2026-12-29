// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Realtime.Hubs.Referee.Models.Requests;
using osu.Game.Online.API;
using osu.Game.Online.Rooms;
using GameRollRequest = osu.Game.Online.Multiplayer.RollRequest;
using GameSetLockStateRequest = osu.Game.Online.Multiplayer.SetLockStateRequest;
using MultiplayerRoomSettings = osu.Game.Online.Multiplayer.MultiplayerRoomSettings;
using MultiplayerRoomUser = osu.Game.Online.Multiplayer.MultiplayerRoomUser;

namespace g0v0.Server.Realtime.Hubs.Referee;

/// <summary>
/// The room-mutating half of the referee hub: settings, playlist, match flow
/// and user placement. Every operation runs through <c>InRoom</c>, which holds
/// the room lock and verifies the caller is a joined referee.
/// </summary>
public sealed partial class RefereeHub
{
    /// <inheritdoc />
    public Task ChangeRoomSettings(long roomId, ChangeRoomSettingsRequest request)
        => InRoom(roomId, room =>
        {
            MultiplayerRoomSettings settings = room.CloneSettings();

            if (request.Name != null)
            {
                settings.Name = request.Name;
            }

            if (request.Password != null)
            {
                settings.Password = request.Password;
            }

            if (request.MatchType != null)
            {
                settings.MatchType = (osu.Game.Online.Rooms.MatchType)request.MatchType.Value;
            }

            if (request.MaxParticipants.HasValue)
            {
                // Zero removes the participant limit.
                settings.MaxParticipants = request.MaxParticipants.Value == 0 ? null : request.MaxParticipants.Value;
            }

            return room.ChangeRoomSettings(settings);
        });

    /// <inheritdoc />
    public Task EditCurrentPlaylistItem(long roomId, EditCurrentPlaylistItemRequest request)
        => InRoom(roomId, async room =>
        {
            if (room.Playlist.Count == 0)
            {
                throw RefereeError.PlaylistItemNotFound.ToException();
            }

            MultiplayerPlaylistItem updated = await ApplyUpdatesToPlaylistItem(request, room.CurrentItem);
            await room.EditPlaylistItem(UserId, updated);
        });

    /// <inheritdoc />
    public Task AddPlaylistItem(long roomId, AddPlaylistItemRequest request)
        => InRoom(roomId, async room =>
        {
            Beatmap beatmap = await GetRefereeBeatmap(request.BeatmapId, request.RulesetId);

            MultiplayerPlaylistItem item = new()
            {
                OwnerID = UserId,
                BeatmapID = beatmap.Id,
                BeatmapChecksum = beatmap.Checksum ?? string.Empty,
                RulesetID = request.RulesetId,
                RequiredMods = request.RequiredMods.Select(mod => mod.ToApiMod()).ToArray(),
                AllowedMods = request.AllowedMods.Select(mod => mod.ToApiMod()).ToArray(),
                StarRating = beatmap.DifficultyRating,
                Freestyle = request.Freestyle,
            };

            await room.AddPlaylistItem(UserId, item);
        });

    /// <inheritdoc />
    public Task EditPlaylistItem(long roomId, EditPlaylistItemRequest request)
        => InRoom(roomId, async room =>
        {
            MultiplayerPlaylistItem oldItem = room.Playlist.SingleOrDefault(item => item.ID == request.PlaylistItemId)
                                              ?? throw RefereeError.PlaylistItemNotFound.ToException();

            await room.EditPlaylistItem(UserId, await ApplyUpdatesToPlaylistItem(request, oldItem));
        });

    /// <inheritdoc />
    public Task RemovePlaylistItem(long roomId, RemovePlaylistItemRequest request)
        => InRoom(roomId, room =>
        {
            MultiplayerPlaylistItem item = room.Playlist.SingleOrDefault(current => current.ID == request.PlaylistItemId)
                                           ?? throw RefereeError.PlaylistItemNotFound.ToException();
            return room.RemovePlaylistItem(UserId, item.ID);
        });

    /// <inheritdoc />
    public Task Roll(long roomId, RollRequest? request)
        => InRoom(roomId, room => room.HandleUserRequest(UserId, new GameRollRequest { Max = request?.Max }));

    /// <inheritdoc />
    public Task MoveUser(long roomId, MoveUserRequest request)
        => InRoom(roomId, room =>
        {
            MultiplayerRoomUser target = room.Users.SingleOrDefault(user => user.UserID == request.UserId)
                                         ?? throw RefereeError.UserNotInRoom.ToException();

            return room.MoveUser(target, request.Slot, (int?)request.Team);
        });

    /// <inheritdoc />
    public Task SetLockState(long roomId, SetLockStateRequest request)
        => InRoom(roomId, room => room.HandleUserRequest(UserId, new GameSetLockStateRequest { Locked = request.Locked }));

    /// <inheritdoc />
    public Task StartMatch(long roomId, StartGameplayRequest request)
        => InRoom(roomId, room => room.StartMatch(request.Countdown is null ? null : TimeSpan.FromSeconds(request.Countdown.Value)));

    /// <inheritdoc />
    public Task StopMatchCountdown(long roomId)
        => InRoom(roomId, room => room.StopMatchCountdown());

    /// <inheritdoc />
    public Task AbortMatch(long roomId)
        => InRoom(roomId, room => room.AbortMatch());

    /// <summary>
    /// Applies the requested edits to a playlist item, resolving the new beatmap
    /// and resetting the mods when the ruleset changes without new mods being given.
    /// </summary>
    /// <param name="request">The requested edits.</param>
    /// <param name="oldPlaylistItem">The playlist item being edited.</param>
    /// <returns>The updated playlist item, ready to be submitted to the room.</returns>
    private async Task<MultiplayerPlaylistItem> ApplyUpdatesToPlaylistItem(
        EditPlaylistItemRequestParameters request,
        MultiplayerPlaylistItem oldPlaylistItem)
    {
        int newBeatmapId = request.BeatmapId ?? oldPlaylistItem.BeatmapID;

        int oldRuleset = oldPlaylistItem.RulesetID;
        int newRuleset = request.RulesetId ?? oldRuleset;
        Beatmap beatmap = await GetRefereeBeatmap(newBeatmapId, newRuleset);

        // Changing the ruleset without specifying mods resets them, since the
        // previous mods may not exist in the new ruleset.
        IEnumerable<APIMod> newRequiredMods = oldRuleset != newRuleset && request.RequiredMods == null
            ? []
            : request.RequiredMods?.Select(mod => mod.ToApiMod()) ?? oldPlaylistItem.RequiredMods;
        IEnumerable<APIMod> newAllowedMods = oldRuleset != newRuleset && request.AllowedMods == null
            ? []
            : request.AllowedMods?.Select(mod => mod.ToApiMod()) ?? oldPlaylistItem.AllowedMods;

        return new MultiplayerPlaylistItem
        {
            ID = oldPlaylistItem.ID,
            OwnerID = oldPlaylistItem.OwnerID,
            BeatmapID = newBeatmapId,
            BeatmapChecksum = beatmap.Checksum ?? string.Empty,
            RulesetID = newRuleset,
            RequiredMods = newRequiredMods,
            AllowedMods = newAllowedMods,
            Expired = oldPlaylistItem.Expired,
            PlaylistOrder = oldPlaylistItem.PlaylistOrder,
            PlayedAt = oldPlaylistItem.PlayedAt,
            StarRating = beatmap.DifficultyRating,
            Freestyle = request.Freestyle ?? oldPlaylistItem.Freestyle,
            WinCondition = oldPlaylistItem.WinCondition,
        };
    }
}