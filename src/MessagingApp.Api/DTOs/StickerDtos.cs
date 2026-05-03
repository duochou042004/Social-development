namespace MessagingApp.Api.DTOs;

public record StickerPackDto(
    Guid Id,
    string Name,
    string? Description,
    string IconUrl,
    bool IsDefault,
    int StickerCount,
    DateTime CreatedAt
);

public record StickerDto(
    Guid Id,
    Guid StickerPackId,
    string ImageUrl,
    string? Name,
    int Order
);

public record AddStickerPackRequest(Guid StickerPackId);

public record ReorderStickerPacksRequest(List<Guid> OrderedPackIds);

public record CreateStickerPackRequest(
    string Name,
    string? Description,
    string IconUrl,
    bool IsDefault
);

public record AddStickerRequest(
    Guid PackId,
    string ImageUrl,
    string? Name,
    int Order
);
