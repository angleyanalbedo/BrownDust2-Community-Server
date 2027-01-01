using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using Bd2.Server.Common.DB;
using Bd2.Server.Common.Proto.Design.common;

namespace Bd2.Server.Common.Managers;

public static class PackManager
{
    private static readonly Dictionary<int, PackTable> Packs;
    private static readonly Dictionary<int, int> NextPackIds;

    static PackManager()
    {
        Packs = new();
        NextPackIds = new();
        using (var conn = new SQLiteConnection($"Data Source={DesignDbHelper.GetCommonDbPath()};Version=3;Read Only=True;"))
        {
            conn.Open();
            using var cmd = new SQLiteCommand("SELECT id, nextPackId FROM PackTable", conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                NextPackIds[Convert.ToInt32(reader["id"])] = Convert.ToInt32(reader["nextPackId"]);
            }
        }
        foreach (var row in DesignDbHelper.LoadRawFromCommon("PackTable"))
        {
            try
            {
                var pack = PackTable.Parser.ParseFrom(row.ProtoBuf);
                Packs[pack.Id != 0 ? pack.Id : (int)row.Id] = pack;
            }
            catch (Exception ex) { Console.WriteLine($"[PackManager] skipped PackTable row {row.Id}: {ex.Message}"); }
        }
    }

    public static int GetNextPackId(int packId)
        => NextPackIds.TryGetValue(packId, out var nextPackId) && nextPackId > 0
            ? nextPackId
            : (Packs.TryGetValue(packId, out var pack) ? pack.NextPackId : 0);

    public static string GetName(int packId, string language = "zh-CN")
    {
        if (!Packs.TryGetValue(packId, out var pack)) return $"Pack {packId}";
        var textId = pack.PackNameTextId != 0 ? pack.PackNameTextId : pack.PackDescNameTextId;
        var name = textId == 0 ? "" : NameTextManager.GetText(textId, language);
        if (name.StartsWith("#") && textId != 0) name = LocalTextManager.GetText(textId, language);
        return string.IsNullOrWhiteSpace(name) || name.StartsWith("#") ? $"Pack {packId}" : name;
    }
}
