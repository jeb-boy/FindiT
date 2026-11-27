export type ItemType = "Lost" | "Found";
export type ItemStatus = "Pending" | "Approved" | "Rejected" | "Claimed" | "Returned" | "Archived";
export type ClaimStatus = "Pending" | "Approved" | "Rejected";

export interface Category { id: number; name: string }
export interface Item {
  id: number;
  title: string;
  description: string;
  type: ItemType;
  status: ItemStatus;
  location: string;
  latitude?: number | null;
  longitude?: number | null;
  dateOccurred: string;
  imageUrl?: string | null;
  categoryId: number;
  category?: Category;
  reporterId?: number | null;
  reporterName: string;
  reporterEmail: string;
  contactInfo?: string | null;
  qrCode?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

export interface Claim {
  id: number;
  itemId: number;
  item?: Item;
  claimantName: string;
  claimantEmail: string;
  proofDescription: string;
  status: ClaimStatus;
  adminNotes?: string | null;
  createdAt: string;
  resolvedAt?: string | null;
}

export interface Notification {
  id: number;
  title: string;
  message: string;
  type: string;
  isRead: boolean;
  relatedItemId?: number | null;
  createdAt: string;
}

export interface CampusLocation {
  id: number;
  name: string;
  building: string;
  latitude: number;
  longitude: number;
  description?: string | null;
}

export interface DashboardSummary {
  totalItems: number;
  lostItems: number;
  foundItems: number;
  pendingClaims: number;
  returnedItems: number;
  approvedClaims?: number;
}

export interface PagedItems {
  items: Item[];
  total: number;
  page: number;
  pageSize: number;
  totalPages: number;
}
