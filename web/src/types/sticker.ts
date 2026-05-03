export interface StickerPack {
  id: string;
  name: string;
  description?: string;
  iconUrl: string;
  isDefault: boolean;
  stickerCount: number;
  createdAt: string;
}

export interface Sticker {
  id: string;
  stickerPackId: string;
  imageUrl: string;
  name?: string;
  order: number;
}

export interface AddStickerPackRequest {
  stickerPackId: string;
}

export interface ReorderStickerPacksRequest {
  orderedPackIds: string[];
}
