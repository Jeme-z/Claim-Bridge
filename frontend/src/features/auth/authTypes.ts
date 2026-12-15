export interface UserProfile {
  id: number;
  employeeCode: string;
  fullName: string;
  email: string;
  jobTitle: string;
  departmentId: number | null;
  departmentName: string | null;
  isActive: boolean;
  roles: string[];
  permissions: string[];
}

export interface AuthTokenResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  user: UserProfile;
}

export interface UserSession {
  id: number;
  jti: string;
  ipAddress: string | null;
  userAgent: string | null;
  createdAt: string;
  expiresAt: string;
  revokedAt: string | null;
  isActive: boolean;
}

export interface ForgotPasswordResponse {
  message: string;
  developmentResetToken?: string | null;
}
