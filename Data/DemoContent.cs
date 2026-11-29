using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Nesiller.Data;

public static class DemoContent
{
    private record Entry(string Kind, string Id, JsonElement Content, string? PreviousJson, bool Featured);

    public static async Task Apply(PortalDb db)
    {
        using var stream = typeof(DemoContent).Assembly.GetManifestResourceStream("Nesiller.DemoContent.json")
            ?? throw new InvalidOperationException("Portal başlangıç içerikleri bulunamadı.");
        var entries = await JsonSerializer.DeserializeAsync<Entry[]>(stream)
            ?? throw new InvalidOperationException("Portal başlangıç içerikleri okunamadı.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var entry in entries)
        {
            var json = entry.Content.GetRawText();
            if (entry.PreviousJson is string previous)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "Content" ("Kind", "Id", "Json", "State", "Featured")
                    VALUES ({entry.Kind}, {entry.Id}, {json}, 'Yayımlandı', {entry.Featured})
                    ON CONFLICT ("Kind", "Id") DO UPDATE SET "Json" = EXCLUDED."Json"
                    WHERE "Content"."Json" = {previous} AND "Content"."State" = 'Yayımlandı'
                          AND "Content"."Featured" = EXCLUDED."Featured"
                    """);
            }
            else
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "Content" ("Kind", "Id", "Json", "State", "Featured")
                    VALUES ({entry.Kind}, {entry.Id}, {json}, 'Yayımlandı', {entry.Featured})
                    ON CONFLICT ("Kind", "Id") DO NOTHING
                    """);
            }
        }
        await transaction.CommitAsync();
    }
}
