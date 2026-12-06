using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace SettingsPresentation;

// Uses the existing game's SettingRow readers, writers and save operation.
internal sealed class V107SettingsData {
    static readonly string[] Toggle = { "关", "开" };
    static readonly (string Key, string Id, string[] Choices)[] Bindings = {
        ("jelly", "jellyEyes", Toggle),
        ("jellyAmount", "jellyEyeIntensity", null),
        ("emotes", "animatedOverheadEmotes", Toggle),
        ("quality", "highQualityEmoji", new[] { "标准", "高清" }),
        ("loops", "overheadEmoteLoops", null),
        ("limit", "maxVisibleEmotes", null),
        ("nonsocial", "nonSocialReactionFaces", Toggle),
        ("social", "socialReactionFaces", Toggle),
        ("replace", "replaceNativeInteractionEmotes", Toggle),
        ("hands", "dailyHandActions", Toggle),
        ("grip", "equipmentGrip", Toggle),
        ("weapons", "authoredWeaponModels", Toggle),
        ("effects", "weaponEffects", Toggle),
        ("apparelColor", "automaticApparelColors", new[] { "不随机染色", "精选随机配色" }),
        ("missingApparel", "useCartonForMissingApparel", new[] { "不显示", "纸盒替代" }),
        ("hideFailedApparelFit", "hideFailedApparelFit", Toggle),
    };
    static readonly Dictionary<string, (string Key, string Id, string[] Choices)> ByKey =
        Bindings.ToDictionary(binding => binding.Key, StringComparer.Ordinal);
    readonly Func<(SettingChapter[] Sections, Action Save)> openModel;
    readonly Action confirmedClear;
    readonly Func<bool> isWarming;
    readonly Dictionary<string, SettingRow> commands;
    readonly Dictionary<string, SettingRow> availability;

    internal V107SettingsData(Func<(SettingChapter[] Sections, Action Save)> openModel,
        Action confirmedClear, Func<bool> isWarming) {
        this.openModel = openModel;
        this.confirmedClear = confirmedClear;
        this.isWarming = isWarming;
        var (sections, save) = openModel();
        commands = sections.SelectMany(ch => ch.Entries).Where(row => row.Kind == ControlKind.Command)
            .ToDictionary(row => row.Id, StringComparer.Ordinal);
        availability = GetRows(new SettingsDraft(sections, save));
    }

    static Dictionary<string, SettingRow> GetRows(SettingsDraft model) {
        var byId = model.Stored.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var rows = new Dictionary<string, SettingRow>(StringComparer.Ordinal);
        foreach (var (key, id, choices) in Bindings) {
            if (key == "apparelColor" && !byId.ContainsKey(id)) continue;
            if (!byId.TryGetValue(id, out var row) || (row.Kind == ControlKind.Step) != (choices == null))
                throw new InvalidOperationException("Missing or incompatible v107 setting: " + id);
            rows.Add(key, row);
        }
        return rows;
    }

    (SettingsDraft Model, Dictionary<string, SettingRow> Rows) ReadModel() {
        var (sections, save) = openModel();
        var model = new SettingsDraft(sections, save);
        return (model, GetRows(model));
    }

    static bool Available(SettingRow row) => row.Available?.Invoke() ?? true;

    internal (bool Face, bool Grip, bool Effects) Availability() =>
        (Available(availability["jelly"]), Available(availability["grip"]), Available(availability["effects"]));

    internal string CacheState() => JsonSerializer.Serialize(new {
        warming = isWarming(),
        status = commands["warm"].Status?.Invoke() ?? ""
    });

    internal void Command(string id) {
        if (id == "warm" && Available(commands["warm"])) commands["warm"].Invoke?.Invoke();
        else if (id == "clearAfterConfirmation" && Available(commands["clear"])) confirmedClear();
    }

    static Dictionary<string, object> Snapshot(SettingsDraft model, Dictionary<string, SettingRow> rows) {
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (key, id, choices) in Bindings) {
            if (!rows.TryGetValue(key, out var row)) continue;
            float value = model.Saved(id);
            result.Add(key, choices == null ? (object)MathF.Round(value * row.DisplayScale) : choices[value == 0 ? 0 : 1]);
        }
        return result;
    }

    internal string Snapshot() {
        var (model, rows) = ReadModel();
        return JsonSerializer.Serialize(Snapshot(model, rows));
    }

    internal string Apply(string json) {
        if (string.IsNullOrEmpty(json) || json.Length > 8192) throw new ArgumentException("Invalid v107 settings payload");
        using var payload = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 2 });
        if (payload.RootElement.ValueKind != JsonValueKind.Object) throw new ArgumentException("Expected v107 settings changes");
        var (model, rows) = ReadModel();
        var updates = new Dictionary<SettingRow, float>();
        foreach (var item in payload.RootElement.EnumerateObject()) {
            if (!rows.TryGetValue(item.Name, out var row)) throw new ArgumentException("Unbound v107 setting: " + item.Name);
            var spec = ByKey[item.Name];
            var value = ReadValue(item, row, spec.Choices);
            if (!Available(row) && value != model.Saved(row.Id))
                throw new InvalidOperationException("Unavailable v107 setting: " + item.Name);
            if (!updates.TryAdd(row, value)) throw new ArgumentException("Duplicate v107 setting: " + item.Name);
        }
        foreach (var (row, value) in updates) model.Set(row.Id, value);
        bool applied, restart;
        try {
            applied = model.Apply(out restart);
        } catch {
            // SettingRow delegates update live fields before the existing write. Undo those updates on failure.
            foreach (var row in updates.Keys) row.Store(model.Saved(row.Id));
            throw;
        }
        return JsonSerializer.Serialize(new { applied, restart, snapshot = Snapshot(model, rows) });
    }

    static float ReadValue(JsonProperty item, SettingRow row, string[] choices) {
        if (choices == null && item.Value.ValueKind == JsonValueKind.Number && item.Value.TryGetInt32(out var n)
            && n >= (double)row.Min * row.DisplayScale && n <= (double)row.Max * row.DisplayScale)
            return n / row.DisplayScale;
        if (choices != null && item.Value.ValueKind == JsonValueKind.String) {
            int index = Array.IndexOf(choices, item.Value.GetString());
            if (index >= 0) return index;
        }
        throw new ArgumentException("Invalid v107 setting value: " + item.Name);
    }
}
