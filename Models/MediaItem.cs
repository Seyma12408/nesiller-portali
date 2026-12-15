namespace Nesiller.Models;

public record MediaItem(string Name, string Link, bool IsPrivate, bool Archived, long Bytes, bool InUse);
