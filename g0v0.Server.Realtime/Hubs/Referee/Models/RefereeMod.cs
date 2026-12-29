// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using MessagePack;
using osu.Game.Online.API;

namespace g0v0.Server.Realtime.Hubs.Referee.Models;

/// <summary>
/// Represents a configured mod.
/// </summary>
/// <implementation>
/// <para>
/// This is basically <see cref="APIMod"/>.
/// The main reason why <see cref="APIMod"/> isn't used directly is serialisation foibles regarding <see cref="Settings"/>.
/// </para>
/// <para>
/// When <c>System.Text.Json</c> is told to convert arbitrary JSON to <see cref="object"/>,
/// it will return <see cref="JsonElement"/>.
/// If left unchecked, this will cause failures later when the <see cref="JsonElement"/> is attempted to be serialised back to lazer clients,
/// which use <see cref="MessagePackSerializer"/>, which does not know what to do with a <see cref="JsonElement"/>.
/// </para>
/// <para>
/// Thus, this class applies a conversion step via <see cref="ToAPIMod"/> that ensures <see cref="JsonElement"/>s get converted to actual C# primitive types,
/// which then can be forwarded to <see cref="MessagePackSerializer"/> without issue.
/// </para>
/// </implementation>
public class RefereeMod
{
    /// <summary>
    /// Gets or sets the acronym of the mod.
    /// </summary>
    [JsonPropertyName("acronym")]
    public string Acronym { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the mod settings.
    /// Should not be provided when in the context of specifying allowed / free mods.
    /// </summary>
    [JsonPropertyName("settings")]
    public IDictionary<string, object>? Settings { get; set; }

    internal static RefereeMod FromAPIMod(APIMod mod) => new RefereeMod
    {
        Acronym = mod.Acronym,
        Settings = mod.Settings,
    };

    internal APIMod ToAPIMod() => new APIMod
    {
        Acronym = Acronym,
        Settings = Settings?.ToDictionary(pair => pair.Key, pair => ToPrimitive(pair.Value), StringComparer.Ordinal) ?? [],
    };

    private static object ToPrimitive(object value) => value switch
    {
        JsonElement element => element.ValueKind switch
        {
            JsonValueKind.String => element.GetString()!,
            JsonValueKind.Number => element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null!,
            _ => throw new Microsoft.AspNetCore.SignalR.HubException("Error 12: Invalid mod setting."),
        },
        _ => value,
    };
}