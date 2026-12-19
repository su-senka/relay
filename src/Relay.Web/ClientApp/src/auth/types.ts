
export interface UserInfo {
  name: string | null;
  id: string | null;
  isSuperAdmin: boolean;
  roles: string[];
  claims: { type: string; value: string }[];
  environment: string;
  /** Ticket-form link from Support:Url; null while it is not configured. */
  supportUrl: string | null;
}
