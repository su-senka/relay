
export interface UserInfo {
  name: string | null;
  
  id: string | null;
  
  isSuperAdmin: boolean;
  roles: string[];
  claims: { type: string; value: string }[];
  
  environment: string;
}
